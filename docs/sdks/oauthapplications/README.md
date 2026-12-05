# OauthApplications

## Overview

### Available Operations

* [List](#list) - Get a list of OAuth applications for an instance
* [Create](#create) - Create an OAuth application
* [Get](#get) - Retrieve an OAuth application by ID
* [Update](#update) - Update an OAuth application
* [Delete](#delete) - Delete an OAuth application
* [UploadLogo](#uploadlogo) - Upload a logo for the OAuth application
* [RotateSecret](#rotatesecret) - Rotate the client secret of the given OAuth application
* [RevokeToken](#revoketoken) - Revoke an OAuth application token

## List

This request returns the list of OAuth applications for an instance.
Results can be paginated using the optional `limit` and `offset` query parameters.
The OAuth applications are ordered by descending creation date.
Most recent OAuth applications will be returned first.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="ListOAuthApplications" method="get" path="/oauth_applications" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;
using Clerk.BackendAPI.Models.Operations;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

ListOAuthApplicationsRequest req = new ListOAuthApplicationsRequest() {
    Limit = 20,
    Offset = 10,
};

var res = await sdk.OauthApplications.ListAsync(req);

// handle response
```

### Parameters

| Parameter                                                                               | Type                                                                                    | Required                                                                                | Description                                                                             |
| --------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| `request`                                                                               | [ListOAuthApplicationsRequest](../../Models/Operations/ListOAuthApplicationsRequest.md) | :heavy_check_mark:                                                                      | The request object to use for the request.                                              |

### Response

**[ListOAuthApplicationsResponse](../../Models/Operations/ListOAuthApplicationsResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 400, 403, 422                              | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## Create

Creates a new OAuth application with the given name and callback URL for an instance.
The callback URL must be a valid URL.
All URL schemes are allowed such as `http://`, `https://`, `myapp://`, etc...

To pre-register a client identified by a Client ID Metadata Document (CIMD), set
`client_id_metadata_document_url` instead. This requires the new OAuth provider. Only `name` and `scopes` may
change it: the metadata document defines the redirect URIs, and Clerk makes the client public with the consent
screen and PKCE, without device authorization or token exchange. A request that asks for anything else, such as
redirect URIs or `consent_screen_enabled: false`, is rejected. When the instance
already has an implicitly provisioned client for the URL, that client becomes pre-registered and keeps its
stored metadata, and its existing scopes unless `scopes` is non-empty. For a new client, the metadata document is fetched before the response is returned. If the
fetch fails, the client is still registered and `client_id_metadata_document_details.metadata_status` is
`error`. CIMD clients are public and never have a client secret.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="CreateOAuthApplication" method="post" path="/oauth_applications" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;
using Clerk.BackendAPI.Models.Operations;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

CreateOAuthApplicationRequestBody req = new CreateOAuthApplicationRequestBody() {
    Name = "Example App",
    ClientIdMetadataDocumentUrl = "https://mcp-client.example.com/oauth/client-metadata.json",
    Scopes = "profile email public_metadata",
    Public = true,
};

var res = await sdk.OauthApplications.CreateAsync(req);

// handle response
```

### Parameters

| Parameter                                                                                         | Type                                                                                              | Required                                                                                          | Description                                                                                       |
| ------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------- |
| `request`                                                                                         | [CreateOAuthApplicationRequestBody](../../Models/Operations/CreateOAuthApplicationRequestBody.md) | :heavy_check_mark:                                                                                | The request object to use for the request.                                                        |

### Response

**[CreateOAuthApplicationResponse](../../Models/Operations/CreateOAuthApplicationResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 400, 403, 422                              | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## Get

Fetches the OAuth application whose ID matches the provided `id` in the path.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="GetOAuthApplication" method="get" path="/oauth_applications/{oauth_application_id}" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.OauthApplications.GetAsync(oauthApplicationId: "oauth_app_12345");

// handle response
```

### Parameters

| Parameter                       | Type                            | Required                        | Description                     | Example                         |
| ------------------------------- | ------------------------------- | ------------------------------- | ------------------------------- | ------------------------------- |
| `OauthApplicationId`            | *string*                        | :heavy_check_mark:              | The ID of the OAuth application | oauth_app_12345                 |

### Response

**[GetOAuthApplicationResponse](../../Models/Operations/GetOAuthApplicationResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 403, 404                                   | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## Update

Updates an existing OAuth application.

For a client identified by a Client ID Metadata Document (`client_id_metadata_document` is true), only
`name` and `scopes` can be updated. Its metadata document and Clerk define the other values, and a request
that would change one of them is rejected. An empty `scopes`
value resets the client to the instance's default scopes.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="UpdateOAuthApplication" method="patch" path="/oauth_applications/{oauth_application_id}" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;
using Clerk.BackendAPI.Models.Operations;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.OauthApplications.UpdateAsync(
    oauthApplicationId: "oauth_app_67890",
    requestBody: new UpdateOAuthApplicationRequestBody() {
        Name = "Updated OAuth App Name",
        Scopes = "profile email public_metadata private_metadata",
    }
);

// handle response
```

### Parameters

| Parameter                                                                                         | Type                                                                                              | Required                                                                                          | Description                                                                                       | Example                                                                                           |
| ------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------- |
| `OauthApplicationId`                                                                              | *string*                                                                                          | :heavy_check_mark:                                                                                | The ID of the OAuth application to update                                                         | oauth_app_67890                                                                                   |
| `RequestBody`                                                                                     | [UpdateOAuthApplicationRequestBody](../../Models/Operations/UpdateOAuthApplicationRequestBody.md) | :heavy_check_mark:                                                                                | N/A                                                                                               |                                                                                                   |

### Response

**[UpdateOAuthApplicationResponse](../../Models/Operations/UpdateOAuthApplicationResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 400, 403, 404, 422                         | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## Delete

Deletes the given OAuth application.
This is not reversible.

Deleting a client identified by a Client ID Metadata Document removes it from the instance's pre-registered
clients and revokes its tokens. Unless the instance only allows pre-registered clients, the client's next
OAuth flow provisions it again as an implicitly allowed client.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="DeleteOAuthApplication" method="delete" path="/oauth_applications/{oauth_application_id}" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.OauthApplications.DeleteAsync(oauthApplicationId: "oauth_app_09876");

// handle response
```

### Parameters

| Parameter                                 | Type                                      | Required                                  | Description                               | Example                                   |
| ----------------------------------------- | ----------------------------------------- | ----------------------------------------- | ----------------------------------------- | ----------------------------------------- |
| `OauthApplicationId`                      | *string*                                  | :heavy_check_mark:                        | The ID of the OAuth application to delete | oauth_app_09876                           |

### Response

**[DeleteOAuthApplicationResponse](../../Models/Operations/DeleteOAuthApplicationResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 403, 404                                   | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## UploadLogo

Set or replace an OAuth application's logo by uploading an image file.
This endpoint uses the `multipart/form-data` request content type and accepts a file of image type.
The file size cannot exceed 10MB.
Only the following file content types are supported: `image/jpeg`, `image/png`, `image/gif`, `image/webp`.
Clients identified by a Client ID Metadata Document don't support custom logos. Their `client_image_url` is
the logo Clerk imports from the metadata document's `logo_uri`.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="UploadOAuthApplicationLogo" method="put" path="/oauth_applications/{oauth_application_id}/logo" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.OauthApplications.UploadLogoAsync(oauthApplicationId: "<id>");

// handle response
```

### Parameters

| Parameter                                                                                                 | Type                                                                                                      | Required                                                                                                  | Description                                                                                               |
| --------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------- |
| `OauthApplicationId`                                                                                      | *string*                                                                                                  | :heavy_check_mark:                                                                                        | The ID of the OAuth application for which to upload a logo                                                |
| `RequestBody`                                                                                             | [UploadOAuthApplicationLogoRequestBody](../../Models/Operations/UploadOAuthApplicationLogoRequestBody.md) | :heavy_minus_sign:                                                                                        | N/A                                                                                                       |

### Response

**[UploadOAuthApplicationLogoResponse](../../Models/Operations/UploadOAuthApplicationLogoResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 400, 403, 404, 413, 422                    | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## RotateSecret

Rotates the OAuth application's client secret.
When the client secret is rotated, make sure to update it in authorized OAuth clients.
Clients identified by a Client ID Metadata Document are public and have no client secret to rotate.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="RotateOAuthApplicationSecret" method="post" path="/oauth_applications/{oauth_application_id}/rotate_secret" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.OauthApplications.RotateSecretAsync(oauthApplicationId: "oauth_application_12345");

// handle response
```

### Parameters

| Parameter                                                             | Type                                                                  | Required                                                              | Description                                                           | Example                                                               |
| --------------------------------------------------------------------- | --------------------------------------------------------------------- | --------------------------------------------------------------------- | --------------------------------------------------------------------- | --------------------------------------------------------------------- |
| `OauthApplicationId`                                                  | *string*                                                              | :heavy_check_mark:                                                    | The ID of the OAuth application for which to rotate the client secret | oauth_application_12345                                               |

### Response

**[RotateOAuthApplicationSecretResponse](../../Models/Operations/RotateOAuthApplicationSecretResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 403, 404, 422                              | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |

## RevokeToken

Revoke both OAuth access token and refresh token for the associated grant for the given OAuth application.
The request may specify either token.
JWT access tokens cannot be revoked.

### Example Usage

<!-- UsageSnippet language="csharp" operationID="RevokeOAuthApplicationToken" method="post" path="/oauth_applications/{oauth_application_id}/revoke_token" -->
```csharp
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;
using Clerk.BackendAPI.Models.Operations;

var sdk = new ClerkBackendApi(bearerAuth: "<YOUR_BEARER_TOKEN_HERE>");

var res = await sdk.OauthApplications.RevokeTokenAsync(
    oauthApplicationId: "<id>",
    requestBody: new RevokeOAuthApplicationTokenRequestBody() {
        Token = "<value>",
    }
);

// handle response
```

### Parameters

| Parameter                                                                                                   | Type                                                                                                        | Required                                                                                                    | Description                                                                                                 |
| ----------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------- |
| `OauthApplicationId`                                                                                        | *string*                                                                                                    | :heavy_check_mark:                                                                                          | The ID of the OAuth application for which to revoke the token                                               |
| `RequestBody`                                                                                               | [RevokeOAuthApplicationTokenRequestBody](../../Models/Operations/RevokeOAuthApplicationTokenRequestBody.md) | :heavy_check_mark:                                                                                          | N/A                                                                                                         |

### Response

**[RevokeOAuthApplicationTokenResponse](../../Models/Operations/RevokeOAuthApplicationTokenResponse.md)**

### Errors

| Error Type                                 | Status Code                                | Content Type                               |
| ------------------------------------------ | ------------------------------------------ | ------------------------------------------ |
| Clerk.BackendAPI.Models.Errors.ClerkErrors | 400, 403, 404, 422                         | application/json                           |
| Clerk.BackendAPI.Models.Errors.SDKError    | 4XX, 5XX                                   | \*/\*                                      |