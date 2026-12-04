#nullable enable
namespace JwksHelpers.Tests
{
    using Clerk.BackendAPI.Helpers.Jwks;
    using Microsoft.AspNetCore.Http;
    using Newtonsoft.Json;
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Xunit;

    /// <summary>
    ///     Session tokens signed with ES256 (ECDSA P-256) next to the instance's RS256 key. The JWKS
    ///     then holds an RSA key with the bare instance id as kid and an EC key with a composite
    ///     ins_&lt;id&gt;:&lt;key id&gt; kid. Tokens are signed by hand, so ES256 signatures are the raw
    ///     R||S form JWS uses, independent of how the verifier's library signs.
    /// </summary>
    public class Es256SessionTokenTests : IDisposable
    {
        private const string RsaKid = "ins_es256";
        private const string EcKid = "ins_es256:ik_es256";

        // The JWKS cache is static and scoped by API URL, API version and secret key, so each test gets its own key.
        private readonly string SecretKey = $"sk_test_es256_{Guid.NewGuid():N}";
        private readonly HttpListener listener = new HttpListener();
        private readonly string apiUrl;
        private readonly RSA rsa = RSA.Create(2048);
        private readonly ECDsa ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        private string jwks;
        private int fetchCount;

        public Es256SessionTokenTests()
        {
            jwks = Jwks(RsaJwk(rsa, RsaKid), EcJwk(ec, EcKid));

            var port = FreePort();
            apiUrl = $"http://127.0.0.1:{port}";
            listener.Prefixes.Add($"{apiUrl}/");
            listener.Start();
            _ = Task.Run(ServeAsync);
        }

        public void Dispose()
        {
            listener.Close();
            rsa.Dispose();
            ec.Dispose();
        }

        private VerifyTokenOptions RemoteOptions() => new VerifyTokenOptions(secretKey: SecretKey, apiUrl: apiUrl);

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_CompositeKid_Verifies()
        {
            var token = SignEs256(ec, EcKid);

            var claims = await VerifyToken.VerifyTokenAsync(token, RemoteOptions());

            Assert.Equal("es256", claims.FindFirst("test")?.Value);
            Assert.Equal(1, fetchCount);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_Rs256StillVerifies()
        {
            var token = SignRs256(rsa, RsaKid);

            var claims = await VerifyToken.VerifyTokenAsync(token, RemoteOptions());

            Assert.Equal("es256", claims.FindFirst("test")?.Value);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_Es256HeaderWithRsaKey_Rejected()
        {
            // An ES256 token whose kid names the RSA key. The RSA key permits only RS* algorithms.
            var token = SignEs256(ec, RsaKid);

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(token, RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_Rs256HeaderWithEcKey_Rejected()
        {
            // An RS256 token whose kid names the EC key. The EC key permits only ES256.
            var token = SignRs256(rsa, EcKid);

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(token, RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_JwkAlgMismatch_Rejected()
        {
            // An EC P-256 JWK that names a different alg must not verify ES256.
            var jwk = EcJwk(ec, EcKid);
            jwk["alg"] = "ES384";
            jwks = Jwks(jwk);

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_EcJwkWithoutAlg_Verifies()
        {
            // kty EC and crv P-256 alone permit ES256.
            var jwk = EcJwk(ec, EcKid);
            jwk.Remove("alg");
            jwks = Jwks(jwk);

            var claims = await VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), RemoteOptions());

            Assert.Equal("es256", claims.FindFirst("test")?.Value);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_P384EcJwk_RejectsEs256()
        {
            using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
            var jwk = EcJwk(p384, EcKid);
            jwk["crv"] = "P-384";
            jwk.Remove("alg");
            jwks = Jwks(jwk);

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_RsaJwkWithoutAlg_RejectsEs256()
        {
            var jwk = RsaJwk(rsa, RsaKid);
            jwk.Remove("alg");
            jwks = Jwks(jwk);

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, RsaKid), RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Jwks_WrongSignature_Rejected()
        {
            using var otherEc = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var token = SignEs256(otherEc, EcKid);

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(token, RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Theory]
        [InlineData("none")]
        [InlineData("HS256")]
        [InlineData("ES384")]
        [InlineData("PS256")]
        public async Task TestVerifyTokenEs256_UnsupportedAlg_RejectedWithoutFetch(string alg)
        {
            var token = Sign(new { alg, typ = "JWT", kid = RsaKid }, data => alg == "HS256"
                ? new HMACSHA256(Encoding.UTF8.GetBytes(SecretKey)).ComputeHash(data)
                : Array.Empty<byte>());

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(token, RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID, ex.Reason);
            Assert.Equal(0, fetchCount);
        }

        [Theory]
        [InlineData("{\"alg\":[1],\"kid\":\"ins_es256\"}")]
        [InlineData("{\"alg\":\"RS256\",\"kid\":[1]}")]
        public async Task TestVerifyTokenEs256_NonStringHeaderParameter_RejectedAsInvalid(string header)
        {
            var token = Base64Url(header) + "." + Base64Url("{\"sub\":\"user_es256\"}") + "." + Base64Url("sig");

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(token, RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID, ex.Reason);
            Assert.Equal(0, fetchCount);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_JwksUnreachable_FailedToLoad()
        {
            // Nothing listens on this port, so the JWKS request fails to connect.
            var options = new VerifyTokenOptions(secretKey: SecretKey, apiUrl: $"http://127.0.0.1:{FreePort()}");

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), options));

            Assert.Equal(TokenVerificationErrorReason.JWK_FAILED_TO_LOAD, ex.Reason);
            Assert.IsType<System.Net.Http.HttpRequestException>(ex.InnerException);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_UnknownKid_RefetchesOnceThenVerifies()
        {
            // GIVEN a cached JWKS that only holds the RSA key
            jwks = Jwks(RsaJwk(rsa, RsaKid));
            await VerifyToken.VerifyTokenAsync(SignRs256(rsa, RsaKid), RemoteOptions());
            Assert.Equal(1, fetchCount);

            // WHEN the instance adds an EC key and a token signed with it arrives
            jwks = Jwks(RsaJwk(rsa, RsaKid), EcJwk(ec, EcKid));
            var claims = await VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), RemoteOptions());

            // THEN the unknown kid forces exactly one refetch, and the refreshed set is cached
            Assert.NotNull(claims);
            Assert.Equal(2, fetchCount);
            await VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), RemoteOptions());
            await VerifyToken.VerifyTokenAsync(SignRs256(rsa, RsaKid), RemoteOptions());
            Assert.Equal(2, fetchCount);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_UnknownKid_RefetchesOnceThenFails()
        {
            await VerifyToken.VerifyTokenAsync(SignRs256(rsa, RsaKid), RemoteOptions());
            Assert.Equal(1, fetchCount);

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, "ins_es256:ik_unknown"), RemoteOptions()));

            Assert.Equal(TokenVerificationErrorReason.JWK_KID_MISMATCH, ex.Reason);
            Assert.Equal(2, fetchCount);
            // The error must not reveal which kids the JWKS holds.
            Assert.DoesNotContain(RsaKid, ex.Message);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Refetch_DropsRemovedKeys()
        {
            // GIVEN both keys are cached
            await VerifyToken.VerifyTokenAsync(SignRs256(rsa, RsaKid), RemoteOptions());
            Assert.Equal(1, fetchCount);

            // WHEN the RSA key is removed and a refetch is triggered by an unknown kid
            jwks = Jwks(EcJwk(ec, EcKid));
            await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, "ins_es256:ik_unknown"), RemoteOptions()));
            Assert.Equal(2, fetchCount);

            // THEN the removed RSA key is no longer trusted from the cache
            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignRs256(rsa, RsaKid), RemoteOptions()));
            Assert.Equal(TokenVerificationErrorReason.JWK_KID_MISMATCH, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Pem_Verifies()
        {
            var options = new VerifyTokenOptions(jwtKey: ec.ExportSubjectPublicKeyInfoPem());

            var claims = await VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), options);

            Assert.Equal("es256", claims.FindFirst("test")?.Value);
            Assert.Equal(0, fetchCount);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Pem_Rs256StillVerifies()
        {
            var options = new VerifyTokenOptions(jwtKey: rsa.ExportSubjectPublicKeyInfoPem());

            var claims = await VerifyToken.VerifyTokenAsync(SignRs256(rsa, RsaKid), options);

            Assert.Equal("es256", claims.FindFirst("test")?.Value);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Pem_Es256HeaderWithRsaPem_Rejected()
        {
            var options = new VerifyTokenOptions(jwtKey: rsa.ExportSubjectPublicKeyInfoPem());

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), options));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Pem_Rs256HeaderWithEcPem_Rejected()
        {
            var options = new VerifyTokenOptions(jwtKey: ec.ExportSubjectPublicKeyInfoPem());

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignRs256(rsa, RsaKid), options));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Pem_NonP256EcPem_Rejected()
        {
            using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
            var options = new VerifyTokenOptions(jwtKey: p384.ExportSubjectPublicKeyInfoPem());

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), options));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Pem_IncompatiblePemFallsBackToJwks()
        {
            // An RSA PEM pinned while the instance's ES256 key signs the token, with a secret key configured.
            var options = new VerifyTokenOptions(
                secretKey: SecretKey, jwtKey: rsa.ExportSubjectPublicKeyInfoPem(), apiUrl: apiUrl);

            var claims = await VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), options);

            Assert.Equal("es256", claims.FindFirst("test")?.Value);
            Assert.Equal(1, fetchCount);
        }

        [Fact]
        public async Task TestVerifyTokenEs256_Pem_CompatiblePemWithBadSignatureDoesNotFallBack()
        {
            // The pinned EC PEM permits ES256, so a signature failure is final even with a secret key.
            using var otherEc = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var options = new VerifyTokenOptions(
                secretKey: SecretKey, jwtKey: otherEc.ExportSubjectPublicKeyInfoPem(), apiUrl: apiUrl);

            var ex = await Assert.ThrowsAsync<TokenVerificationException>(
                () => VerifyToken.VerifyTokenAsync(SignEs256(ec, EcKid), options));

            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, ex.Reason);
            Assert.Equal(0, fetchCount);
        }

        [Fact]
        public async Task TestAuthenticateRequestEs256_RsaJwtKeyWithSecretKey_FallsBackToJwks()
        {
            // GIVEN an RSA JWT key while the instance's ES256 key signs the token, plus a secret key.
            // AuthenticateRequestOptions has no API URL option, so the fallback fetch goes to
            // api.clerk.com, which rejects this made-up secret key.
            var arOptions = new AuthenticateRequestOptions(
                secretKey: SecretKey, jwtKey: rsa.ExportSubjectPublicKeyInfoPem());

            var state = await AuthenticateRequest.AuthenticateRequestAsync(
                BearerRequest(SignEs256(ec, EcKid)), arOptions);

            // THEN verification reached the JWKS fetch instead of failing on the pinned key.
            Assert.False(state.IsSignedIn());
            Assert.Equal(TokenVerificationErrorReason.JWK_FAILED_TO_LOAD, state.ErrorReason);
        }

        [Fact]
        public async Task TestAuthenticateRequestEs256_RsaJwtKeyWithoutSecretKey_Rejected()
        {
            var arOptions = new AuthenticateRequestOptions(jwtKey: rsa.ExportSubjectPublicKeyInfoPem());

            var state = await AuthenticateRequest.AuthenticateRequestAsync(
                BearerRequest(SignEs256(ec, EcKid)), arOptions);

            Assert.False(state.IsSignedIn());
            Assert.Equal(TokenVerificationErrorReason.TOKEN_INVALID_SIGNATURE, state.ErrorReason);
        }

        [Fact]
        public async Task TestAuthenticateRequestEs256_EcJwtKey_SignedIn()
        {
            var arOptions = new AuthenticateRequestOptions(jwtKey: ec.ExportSubjectPublicKeyInfoPem());

            var state = await AuthenticateRequest.AuthenticateRequestAsync(
                BearerRequest(SignEs256(ec, EcKid)), arOptions);

            Assert.True(state.IsSignedIn());
        }

        private static HttpRequest BearerRequest(string token)
        {
            var httpContext = new DefaultHttpContext();
            httpContext.Request.Method = "GET";
            httpContext.Request.Headers.Append("Authorization", $"Bearer {token}");
            return httpContext.Request;
        }

        private static string SignEs256(ECDsa key, string kid) =>
            // ECDsa.SignData produces IEEE P1363 (R||S), the JWS encoding.
            Sign(new { alg = "ES256", typ = "JWT", kid }, data => key.SignData(data, HashAlgorithmName.SHA256));

        private static string SignRs256(RSA key, string kid) =>
            Sign(new { alg = "RS256", typ = "JWT", kid },
                data => key.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        private static string Sign(object header, Func<byte[], byte[]> sign)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var payload = new { sub = "user_es256", test = "es256", iat = now - 60, nbf = now - 60, exp = now + 600 };
            var signingInput = Base64Url(JsonConvert.SerializeObject(header)) + "." +
                               Base64Url(JsonConvert.SerializeObject(payload));
            return signingInput + "." + Base64Url(sign(Encoding.ASCII.GetBytes(signingInput)));
        }

        private static Dictionary<string, string> RsaJwk(RSA key, string kid)
        {
            var parameters = key.ExportParameters(false);
            return new Dictionary<string, string>
            {
                ["use"] = "sig", ["kty"] = "RSA", ["alg"] = "RS256", ["kid"] = kid,
                ["n"] = Base64Url(parameters.Modulus!), ["e"] = Base64Url(parameters.Exponent!)
            };
        }

        private static Dictionary<string, string> EcJwk(ECDsa key, string kid)
        {
            var parameters = key.ExportParameters(false);
            return new Dictionary<string, string>
            {
                ["use"] = "sig", ["kty"] = "EC", ["alg"] = "ES256", ["kid"] = kid, ["crv"] = "P-256",
                ["x"] = Base64Url(parameters.Q.X!), ["y"] = Base64Url(parameters.Q.Y!)
            };
        }

        private static string Jwks(params Dictionary<string, string>[] keys) =>
            JsonConvert.SerializeObject(new { keys });

        private static string Base64Url(string value) => Base64Url(Encoding.UTF8.GetBytes(value));

        private static string Base64Url(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static int FreePort()
        {
            var socket = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            socket.Start();
            var port = ((IPEndPoint)socket.LocalEndpoint).Port;
            socket.Stop();
            return port;
        }

        private async Task ServeAsync()
        {
            while (listener.IsListening)
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync();
                }
                catch (Exception)
                {
                    return;
                }

                if (context.Request.Headers["Authorization"] == $"Bearer {SecretKey}" &&
                    context.Request.Url?.AbsolutePath == "/v1/jwks")
                {
                    Interlocked.Increment(ref fetchCount);
                    var body = Encoding.UTF8.GetBytes(jwks);
                    context.Response.ContentType = "application/json";
                    await context.Response.OutputStream.WriteAsync(body, 0, body.Length);
                }
                else
                {
                    context.Response.StatusCode = 401;
                }

                context.Response.Close();
            }
        }
    }
}
