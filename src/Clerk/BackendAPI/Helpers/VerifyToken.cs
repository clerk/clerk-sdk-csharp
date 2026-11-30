using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;

namespace Clerk.BackendAPI.Helpers.Jwks;

public static class VerifyToken
{
    private static readonly Cache _jwkCache = new Cache();

    private static readonly string[] RsaAlgorithms =
    {
        SecurityAlgorithms.RsaSha256,
        SecurityAlgorithms.RsaSha384,
        SecurityAlgorithms.RsaSha512
    };

    private static readonly string[] EcAlgorithms = { SecurityAlgorithms.EcdsaSha256 };

    /// <summary>
    ///     The session token algorithms this SDK verifies. Any other header alg, such as none,
    ///     HS256 or ES384, is rejected before a key is looked up.
    /// </summary>
    private static readonly string[] SupportedAlgorithms = RsaAlgorithms.Concat(EcAlgorithms).ToArray();

    /// <summary>
    ///     Reads and writes the JWKS. <see cref="JsonSerializer.Create()"/> ignores
    ///     <see cref="JsonConvert.DefaultSettings"/>, which the host application may have changed
    ///     (for example to fail on unknown members, which a JWKS may carry).
    /// </summary>
    private static readonly JsonSerializer JwksSerializer = JsonSerializer.Create();

    private static int _pinnedKeyFallbackWarned;

    private const string P256CurveName = "P-256";
    private const int P256CoordinateLength = 32;

    public static async Task<ClaimsPrincipal> VerifyTokenAsync(string token, VerifyTokenOptions options)
    {
        var tokenType = TokenTypeHelper.GetTokenType(token);

        if (tokenType == TokenType.SessionToken)
        {
            return await VerifySessionTokenAsync(token, options);
        }
        else if (TokenTypeHelper.IsMachineToken(token))
        {
            return await VerifyMachineTokenAsync(token, options, tokenType);
        }
        else
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.INVALID_TOKEN_TYPE);
        }
    }

    private static async Task<ClaimsPrincipal> VerifySessionTokenAsync(string token, VerifyTokenOptions options)
    {
        using var signingKey = await ResolveSigningKeyAsync(token, options);

        var tokenHandler = new JwtSecurityTokenHandler();

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = options.Audiences != null,
            ValidAudiences = options.Audiences,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey.SecurityKey,
            // The key decides which algorithms may verify it; the token header only selects among them.
            ValidAlgorithms = signingKey.Algorithms,
            ClockSkew = TimeSpan.FromMilliseconds(options.ClockSkewInMs),
            CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
        };

        ClaimsPrincipal claims;
        try
        {
            claims = tokenHandler.ValidateToken(token, validationParameters, out var validatedToken);
        }
        catch (SecurityTokenExpiredException ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_EXPIRED, ex);
        }
        catch (SecurityTokenNotYetValidException ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_NOT_ACTIVE_YET, ex);
        }
        catch (SecurityTokenInvalidSignatureException ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex);
        }
        catch (SecurityTokenInvalidAudienceException ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID_AUDIENCE, ex);
        }
        catch (Exception ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID, ex);
        }

        if (options.AuthorizedParties != null)
        {
            var azpClaim = claims.FindFirst("azp");
            if (azpClaim != null && !options.AuthorizedParties.Contains(azpClaim.Value))
                throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID_AUTHORIZED_PARTIES);
        }

        var iatClaim = claims.FindFirst("iat");
        if (iatClaim != null && long.Parse(iatClaim.Value) >
            DateTimeOffset.UtcNow.ToUnixTimeSeconds() + options.ClockSkewInMs / 1000)
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_IAT_IN_THE_FUTURE);

        claims = OrganizationClaimsProcessor.ProcessOrganizationClaims(claims);
        return claims;
    }

    /// <summary>
    ///     Resolves the key that verifies a session token: the pinned <see cref="VerifyTokenOptions.JwtKey"/>
    ///     when one is set, otherwise the JWKS key matching the token's kid.
    /// </summary>
    /// <remarks>
    ///     A pinned key that cannot verify the token's algorithm (for example an RSA PEM and an ES256
    ///     token signed by another of the instance's keys) falls back to the JWKS when a secret
    ///     key is configured. A pinned key that permits the algorithm never falls back, even when its
    ///     signature check later fails.
    /// </remarks>
    /// <exception cref="TokenVerificationException">if no usable key could be resolved.</exception>
    private static async Task<SigningKey> ResolveSigningKeyAsync(string token, VerifyTokenOptions options)
    {
        if (options.JwtKey != null)
        {
            var localKey = GetLocalJwtKey(options.JwtKey);
            string alg;
            try
            {
                alg = ParseAlgorithm(ParseHeader(token) ??
                    throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID));
            }
            catch
            {
                localKey.Dispose();
                throw;
            }

            if (localKey.Permits(alg))
                return localKey;

            localKey.Dispose();
            if (string.IsNullOrEmpty(options.SecretKey))
                throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE);

            if (Interlocked.Exchange(ref _pinnedKeyFallbackWarned, 1) == 0)
                Trace.TraceWarning(
                    $"Clerk: the configured JWT key cannot verify {alg} session tokens, so they are verified " +
                    "against the instance's JWKS instead. Update the JWT key from the Clerk Dashboard " +
                    "to keep verifying session tokens without a network call.");
        }

        return await GetRemoteJwtKeyAsync(token, options);
    }

    /// <summary>
    ///     Converts a PEM formatted public key (RSA, or EC on the P-256 curve) to a <see cref="SigningKey"/>
    ///     that can be used for networkless verification.
    /// </summary>
    /// <param name="jwtKey">The PEM formatted public key.</param>
    /// <returns>A signing key created from the provided PEM key.</returns>
    /// <exception cref="TokenVerificationException">if the public key could not be resolved.</exception>
    private static SigningKey GetLocalJwtKey(string jwtKey)
    {
        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(jwtKey.ToCharArray());
            return new SigningKey(rsa, new RsaSecurityKey(rsa), RsaAlgorithms);
        }
        catch (Exception rsaException)
        {
            rsa.Dispose();

            var ecdsa = ECDsa.Create();
            try
            {
                ecdsa.ImportFromPem(jwtKey.ToCharArray());
            }
            catch
            {
                ecdsa.Dispose();
                throw new TokenVerificationException(TokenVerificationErrorReason.JWK_LOCAL_INVALID, rsaException);
            }

            // An EC key on any other curve cannot verify ES256, so it permits no algorithm.
            var algorithms = IsP256(ecdsa.ExportParameters(false).Curve) ? EcAlgorithms : Array.Empty<string>();
            return new SigningKey(ecdsa, new ECDsaSecurityKey(ecdsa), algorithms);
        }
    }

    /// <summary>
    ///     Retrieves the signing key matching the token's kid from Clerk's Backend API JWKS.
    /// </summary>
    /// <remarks>
    ///     The JWKS is cached per Clerk instance. When the cached set does not contain the kid (the
    ///     instance may have added a signing key since), the JWKS is fetched once more, bypassing the
    ///     cache, and the fetched set replaces the cached one.
    /// </remarks>
    /// <param name="token">The token to parse.</param>
    /// <param name="options">The options used for token verification.</param>
    /// <returns>A signing key for the token's kid.</returns>
    /// <exception cref="TokenVerificationException">if the public key could not be resolved.</exception>
    private static async Task<SigningKey> GetRemoteJwtKeyAsync(string token, VerifyTokenOptions options)
    {
        var header = ParseHeader(token) ??
            throw new TokenVerificationException(TokenVerificationErrorReason.JWK_KID_MISMATCH);
        var alg = ParseAlgorithm(header);
        var kid = ReadHeaderParameter(() => header.Kid) ??
            throw new TokenVerificationException(TokenVerificationErrorReason.JWK_KID_MISMATCH);

        var cacheKey = JwksCacheKey(options);

        Jwk? jwk = null;
        if (!options.SkipJwksCache)
            jwk = FindKey(GetCachedJwks(cacheKey), kid);

        if (jwk == null)
        {
            var keys = await FetchJwksAsync(options);
            _jwkCache.Set(cacheKey, SerializeJwks(keys));

            jwk = FindKey(keys, kid) ??
                throw new TokenVerificationException(TokenVerificationErrorReason.JWK_KID_MISMATCH);
        }

        return SigningKeyFromJwk(jwk, alg);
    }

    /// <summary>
    ///     Builds a signing key from a JWK, after checking that the key permits the token's algorithm.
    ///     An RSA key never verifies ES256, and an EC key never verifies RS256.
    /// </summary>
    /// <param name="jwk">The JWK matching the token's kid.</param>
    /// <param name="alg">The token's header algorithm.</param>
    /// <exception cref="TokenVerificationException">if the key is incompatible or malformed.</exception>
    private static SigningKey SigningKeyFromJwk(Jwk jwk, string alg)
    {
        var algorithms = JwkAlgorithms(jwk);
        if (!algorithms.Contains(alg))
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE);

        if (jwk.Kty == JsonWebAlgorithmsKeyTypes.RSA)
        {
            if (jwk.N == null || jwk.E == null)
                throw new TokenVerificationException(TokenVerificationErrorReason.JWK_REMOTE_INVALID);

            var rsa = RSA.Create();
            try
            {
                rsa.ImportParameters(new RSAParameters
                {
                    Modulus = Base64UrlDecode(jwk.N),
                    Exponent = Base64UrlDecode(jwk.E)
                });
                return new SigningKey(rsa, new RsaSecurityKey(rsa), algorithms);
            }
            catch (Exception ex)
            {
                rsa.Dispose();
                throw new TokenVerificationException(TokenVerificationErrorReason.JWK_FAILED_TO_RESOLVE, ex);
            }
        }

        if (jwk.X == null || jwk.Y == null)
            throw new TokenVerificationException(TokenVerificationErrorReason.JWK_REMOTE_INVALID);

        ECDsa ecdsa;
        try
        {
            var x = Base64UrlDecode(jwk.X);
            var y = Base64UrlDecode(jwk.Y);
            if (x.Length != P256CoordinateLength || y.Length != P256CoordinateLength)
                throw new CryptographicException("P-256 coordinates must be 32 bytes long.");

            ecdsa = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = x, Y = y }
            });
        }
        catch (Exception ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.JWK_FAILED_TO_RESOLVE, ex);
        }

        return new SigningKey(ecdsa, new ECDsaSecurityKey(ecdsa), algorithms);
    }

    /// <summary>
    ///     The algorithms a JWK may verify, derived from its kty, crv and alg. When the JWK names an
    ///     alg, that is the only algorithm it permits.
    /// </summary>
    private static string[] JwkAlgorithms(Jwk jwk)
    {
        string[] algorithms;
        if (jwk.Kty == JsonWebAlgorithmsKeyTypes.RSA)
            algorithms = RsaAlgorithms;
        else if (jwk.Kty == JsonWebAlgorithmsKeyTypes.EllipticCurve && jwk.Crv == P256CurveName)
            algorithms = EcAlgorithms;
        else
            return Array.Empty<string>();

        if (jwk.Alg == null)
            return algorithms;

        return algorithms.Contains(jwk.Alg) ? new[] { jwk.Alg } : Array.Empty<string>();
    }

    private static bool IsP256(ECCurve curve)
    {
        var p256 = ECCurve.NamedCurves.nistP256.Oid;
        return curve.IsNamed &&
               (curve.Oid.Value == p256.Value ||
                (curve.Oid.Value == null && curve.Oid.FriendlyName == p256.FriendlyName));
    }

    private static Jwk? FindKey(IEnumerable<Jwk>? keys, string kid) =>
        keys?.FirstOrDefault(key => key.Kid == kid);

    /// <summary>
    ///     Reads the cached JWKS for an instance. A corrupted entry is removed so the caller refetches.
    /// </summary>
    private static List<Jwk>? GetCachedJwks(string cacheKey)
    {
        var cached = _jwkCache.Get(cacheKey);
        if (cached == null)
            return null;

        try
        {
            return DeserializeJwks<List<Jwk>>(cached);
        }
        catch (JsonException)
        {
            _jwkCache.Remove(cacheKey);
            return null;
        }
    }

    private static string SerializeJwks(List<Jwk> keys)
    {
        using var writer = new StringWriter();
        JwksSerializer.Serialize(writer, keys);
        return writer.ToString();
    }

    private static T? DeserializeJwks<T>(string json)
    {
        using var reader = new JsonTextReader(new StringReader(json));
        return JwksSerializer.Deserialize<T>(reader);
    }

    /// <summary>
    ///     Scopes the cached JWKS to the Clerk instance whose credentials fetched it.
    ///     A Clerk kid starts with the instance id, so a cache shared across instances would serve
    ///     one instance's signing key to another instance's verification in the same process,
    ///     letting a token minted by instance B authenticate against instance A.
    /// </summary>
    /// <param name="options">The options used for token verification.</param>
    /// <returns>An instance-scoped cache key. The secret key is hashed, never retained.</returns>
    private static string JwksCacheKey(VerifyTokenOptions options)
    {
        var scope = SHA256.HashData(Encoding.UTF8.GetBytes($"{options.ApiUrl}\0{options.ApiVersion}\0{options.SecretKey}"));
        return Convert.ToHexString(scope);
    }

    /// <summary>
    ///     Decodes a base64url encoded string.
    /// </summary>
    /// <param name="input">The base64url encoded string.</param>
    /// <returns>The decoded byte array.</returns>
    private static byte[] Base64UrlDecode(string input)
    {
        var base64 = input.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }

        return Convert.FromBase64String(base64);
    }

    /// <summary>
    ///     Reads the token header.
    /// </summary>
    /// <param name="token">The token to parse.</param>
    /// <returns>The token header, or null if the token is not a JWT.</returns>
    /// <exception cref="TokenVerificationException">if the header cannot be decoded.</exception>
    private static JwtHeader? ParseHeader(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        if (!handler.CanReadToken(token))
            return null;

        try
        {
            return handler.ReadJwtToken(token).Header;
        }
        catch (Exception ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID, ex);
        }
    }

    /// <summary>
    ///     Returns the header algorithm if it is one this SDK verifies.
    /// </summary>
    /// <exception cref="TokenVerificationException">if the algorithm is missing or unsupported.</exception>
    private static string ParseAlgorithm(JwtHeader header)
    {
        var alg = ReadHeaderParameter(() => header.Alg);
        if (alg == null || !SupportedAlgorithms.Contains(alg))
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID);

        return alg;
    }

    /// <summary>
    ///     Reads a string header parameter. The getters on <see cref="JwtHeader"/> throw when the
    ///     parameter is present but not a string (for example {"alg":[1]}).
    /// </summary>
    /// <exception cref="TokenVerificationException">if the parameter cannot be read.</exception>
    private static string? ReadHeaderParameter(Func<string?> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID, ex);
        }
    }

    /// <summary>
    ///     Fetches the JSON Web Key Set (JWKS) from Clerk's Backend API.
    /// </summary>
    /// <remarks>
    ///     The JWKS is parsed into a hand-written model rather than the generated
    ///     <see cref="Clerk.BackendAPI.Models.Components.Keys"/> model, which has no field for an EC key's y coordinate.
    /// </remarks>
    /// <param name="options">The options used for token verification.</param>
    /// <returns>The JWKS keys.</returns>
    /// <exception cref="TokenVerificationException">if the JWKS cannot be fetched.</exception>
    private static async Task<List<Jwk>> FetchJwksAsync(VerifyTokenOptions options)
    {
        if (string.IsNullOrEmpty(options.SecretKey))
            throw new TokenVerificationException(TokenVerificationErrorReason.SECRET_KEY_MISSING);

        using (var client = new HttpClient())
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.SecretKey);
            var jwksUrl = $"{options.ApiUrl}/{options.ApiVersion}/jwks";


            string responseBody;
            try
            {
                var httpResponse = await client.GetAsync(jwksUrl);
                if (!httpResponse.IsSuccessStatusCode)
                    throw new TokenVerificationException(TokenVerificationErrorReason.JWK_FAILED_TO_LOAD);

                responseBody = await httpResponse.Content.ReadAsStringAsync();
            }
            catch (HttpRequestException ex)
            {
                throw new TokenVerificationException(TokenVerificationErrorReason.JWK_FAILED_TO_LOAD, ex);
            }
            catch (TaskCanceledException ex)
            {
                throw new TokenVerificationException(TokenVerificationErrorReason.JWK_FAILED_TO_LOAD, ex);
            }

            JwksDocument? jwks;
            try
            {
                jwks = DeserializeJwks<JwksDocument>(responseBody);
            }
            catch (JsonException ex)
            {
                throw new TokenVerificationException(TokenVerificationErrorReason.JWK_FAILED_TO_LOAD, ex);
            }

            if (jwks?.Keys == null)
                throw new TokenVerificationException(TokenVerificationErrorReason.JWK_REMOTE_INVALID);

            return jwks.Keys;
        }
    }

    /// <summary>
    /// Verifies machine tokens (M2M, OAuth, API keys) by making API calls to Clerk's backend
    /// </summary>
    /// <param name="token">The machine token to verify</param>
    /// <param name="options">Verification options</param>
    /// <param name="tokenType">The type of machine token</param>
    /// <returns>ClaimsPrincipal containing token information</returns>
    private static async Task<ClaimsPrincipal> VerifyMachineTokenAsync(string token, VerifyTokenOptions options, TokenType tokenType)
    {
        if (options.SecretKey == null && options.MachineSecretKey == null)
            throw new TokenVerificationException(TokenVerificationErrorReason.SECRET_KEY_MISSING);

        var endpoint = TokenTypeHelper.GetVerificationEndpoint(tokenType);
        var verificationUrl = $"{options.ApiUrl}/{options.ApiVersion}{endpoint}";

        using var client = new HttpClient();

        var authToken = options.SecretKey ?? options.MachineSecretKey;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authToken);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var payload = new { secret = token };
        var jsonContent = JsonConvert.SerializeObject(payload);
        var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

        try
        {
            var response = await client.PostAsync(verificationUrl, content);

            if (!response.IsSuccessStatusCode)
            {
                throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID);
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            var tokenData = JsonConvert.DeserializeObject<Dictionary<string, object>>(responseBody);

            if (tokenData == null)
            {
                throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID);
            }

            // Create claims from the token verification response
            var claims = new List<Claim>();

            foreach (var kvp in tokenData)
            {
                if (kvp.Value != null)
                {
                    claims.Add(new Claim(kvp.Key, kvp.Value.ToString()!));
                }
            }

            var identity = new ClaimsIdentity(claims, "ClerkMachineToken");
            return new ClaimsPrincipal(identity);
        }
        catch (HttpRequestException ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.SERVER_ERROR, ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.SERVER_ERROR, ex);
        }
        catch (JsonException ex)
        {
            throw new TokenVerificationException(TokenVerificationErrorReason.TOKEN_INVALID, ex);
        }
    }
    /// <summary>
    ///     The subset of a JSON Web Key Set that session token verification reads.
    /// </summary>
    private sealed class JwksDocument
    {
        [JsonProperty("keys")]
        public List<Jwk>? Keys { get; set; }
    }

    /// <summary>
    ///     The members of a JSON Web Key that session token verification reads: an RSA key (n, e) or
    ///     an EC key (crv, x, y).
    /// </summary>
    private sealed class Jwk
    {
        [JsonProperty("kty")]
        public string? Kty { get; set; }

        [JsonProperty("kid")]
        public string? Kid { get; set; }

        [JsonProperty("alg", NullValueHandling = NullValueHandling.Ignore)]
        public string? Alg { get; set; }

        [JsonProperty("use", NullValueHandling = NullValueHandling.Ignore)]
        public string? Use { get; set; }

        [JsonProperty("n", NullValueHandling = NullValueHandling.Ignore)]
        public string? N { get; set; }

        [JsonProperty("e", NullValueHandling = NullValueHandling.Ignore)]
        public string? E { get; set; }

        [JsonProperty("crv", NullValueHandling = NullValueHandling.Ignore)]
        public string? Crv { get; set; }

        [JsonProperty("x", NullValueHandling = NullValueHandling.Ignore)]
        public string? X { get; set; }

        [JsonProperty("y", NullValueHandling = NullValueHandling.Ignore)]
        public string? Y { get; set; }
    }

    /// <summary>
    ///     A public key together with the algorithms it may verify. Disposing it releases the key.
    /// </summary>
    private sealed class SigningKey : IDisposable
    {
        private readonly AsymmetricAlgorithm _key;

        public SigningKey(AsymmetricAlgorithm key, SecurityKey securityKey, string[] algorithms)
        {
            _key = key;
            SecurityKey = securityKey;
            Algorithms = algorithms;
        }

        public SecurityKey SecurityKey { get; }

        public string[] Algorithms { get; }

        public bool Permits(string alg) => Algorithms.Contains(alg);

        public void Dispose() => _key.Dispose();
    }
}