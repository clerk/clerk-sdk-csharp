# OAuthApplicationWithSecretMetadataStatus

The outcome of the last metadata document fetch, or `metadata_unavailable` when no fetched document backs the client.


## Example Usage

```csharp
using Clerk.BackendAPI.Models.Components;

var value = OAuthApplicationWithSecretMetadataStatus.Ok;
```


## Values

| Name                  | Value                 |
| --------------------- | --------------------- |
| `Ok`                  | ok                    |
| `Error`               | error                 |
| `MetadataUnavailable` | metadata_unavailable  |