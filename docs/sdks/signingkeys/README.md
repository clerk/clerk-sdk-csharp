# SigningKeys

## Overview

### Available Operations

* [List](#list) - List signing keys
* [Promote](#promote) - Promote a signing key
* [Rollback](#rollback) - Roll back to a signing key
* [Revoke](#revoke) - Revoke a signing key

## List

Returns a paginated list of the instance's active (`signing` and `verify_only`) signing keys, ordered newest first.
Revoked keys are excluded. Private key material is never returned.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="ListSigningKeys" method="get" path="/signing_keys" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.SigningKeys.ListAsync(
    limit: 20,
    offset: 10
);

// handle response
```

### Parameters

| Parameter                                                                                                                                 | Type                                                                                                                                      | Required                                                                                                                                  | Description                                                                                                                               | Example                                                                                                                                   |
| ----------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- |
| `Limit`                                                                                                                                   | *long*                                                                                                                                    | :heavy_minus_sign:                                                                                                                        | Applies a limit to the number of results returned.<br/>Can be used for paginating the results together with `offset`.                     | 20                                                                                                                                        |
| `Offset`                                                                                                                                  | *long*                                                                                                                                    | :heavy_minus_sign:                                                                                                                        | Skip the first `offset` results when paginating.<br/>Needs to be an integer greater or equal to zero.<br/>To be used in conjunction with `limit`. | 10                                                                                                                                        |

### Response

**[ListSigningKeysResponse](../../Models/Operations/ListSigningKeysResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 400, 401, 403, 422                         | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## Promote

Promotes a `verify_only` signing key to `signing` so that it signs new tokens, demoting the previously active signing key to `verify_only`.
The demoted key continues to verify existing tokens until it is revoked.

Only promote a new key after all of your token verifiers and JWKS caches have fetched it; otherwise tokens signed by the promoted key may be rejected until caches refresh. The API does not enforce a wait because only you know when your verifiers have the new key.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="PromoteSigningKey" method="post" path="/signing_keys/{signing_key_id}/promote" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.SigningKeys.PromoteAsync(signingKeyId: "<id>");

// handle response
```

### Parameters

| Parameter                             | Type                                  | Required                              | Description                           |
| ------------------------------------- | ------------------------------------- | ------------------------------------- | ------------------------------------- |
| `SigningKeyId`                        | *string*                              | :heavy_check_mark:                    | The ID of the signing key to promote. |

### Response

**[PromoteSigningKeyResponse](../../Models/Operations/PromoteSigningKeyResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 401, 403, 404, 409, 422                    | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## Rollback

Promotes a `verify_only` signing key back to `signing` as a rollback of a previous promotion, demoting the currently active signing key to `verify_only` without scheduling automatic revocation of the demoted key.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="RollbackSigningKey" method="post" path="/signing_keys/{signing_key_id}/rollback" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.SigningKeys.RollbackAsync(signingKeyId: "<id>");

// handle response
```

### Parameters

| Parameter                                  | Type                                       | Required                                   | Description                                |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| `SigningKeyId`                             | *string*                                   | :heavy_check_mark:                         | The ID of the signing key to roll back to. |

### Response

**[RollbackSigningKeyResponse](../../Models/Operations/RollbackSigningKeyResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 401, 403, 404, 409, 422                    | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## Revoke

Revokes a `verify_only` signing key so that it is no longer trusted for token verification or published in JWKS.
The currently active `signing` key cannot be revoked; promote another key first.

Only revoke a demoted key after all tokens signed with it have expired and no verifiers still rely on it. The API does not enforce a wait because only you know when your verifiers no longer need the old key.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="RevokeSigningKey" method="post" path="/signing_keys/{signing_key_id}/revoke" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.SigningKeys.RevokeAsync(signingKeyId: "<id>");

// handle response
```

### Parameters

| Parameter                            | Type                                 | Required                             | Description                          |
| ------------------------------------ | ------------------------------------ | ------------------------------------ | ------------------------------------ |
| `SigningKeyId`                       | *string*                             | :heavy_check_mark:                   | The ID of the signing key to revoke. |

### Response

**[RevokeSigningKeyResponse](../../Models/Operations/RevokeSigningKeyResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 401, 403, 404, 409, 422                    | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |