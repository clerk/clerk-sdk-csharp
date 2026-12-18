# OAuthApplicationWithSecretStatus

Whether the instance currently admits the client. Pre-registered clients are `explicitly_allowed`. Other clients are `blocked` when the instance blocks implicitly allowed clients, and `implicitly_allowed` otherwise.


## Example Usage

```csharp
using Clerk.BackendAPI.Models.Components;

var value = OAuthApplicationWithSecretStatus.ExplicitlyAllowed;
```


## Values

| Name                | Value               |
| ------------------- | ------------------- |
| `ExplicitlyAllowed` | explicitly_allowed  |
| `ImplicitlyAllowed` | implicitly_allowed  |
| `Blocked`           | blocked             |