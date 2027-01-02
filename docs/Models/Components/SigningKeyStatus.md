# SigningKeyStatus

Current lifecycle status of the signing key:
- `signing`: actively signs new tokens and verifies existing tokens.
- `verify_only`: published in JWKS to verify existing tokens, but does not sign new tokens.
- `revoked`: no longer trusted for verification (returned on revoke responses; excluded from list responses).

## Example Usage

```csharp
using Clerk.BackendAPI.Models.Components;

var value = SigningKeyStatus.Signing;
```


## Values

| Name         | Value        |
| ------------ | ------------ |
| `Signing`    | signing      |
| `VerifyOnly` | verify_only  |
| `Revoked`    | revoked      |