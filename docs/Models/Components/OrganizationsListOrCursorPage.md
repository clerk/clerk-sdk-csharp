# OrganizationsListOrCursorPage

A list of organizations. With `metadata` it has no `total_count`, and with `pagination=cursor` it is a
cursor page.


## Supported Types

### Organizations

```csharp
OrganizationsListOrCursorPage.CreateOrganizations(/* values here */);
```

### OrganizationsWithoutTotalCount

```csharp
OrganizationsListOrCursorPage.CreateOrganizationsWithoutTotalCount(/* values here */);
```

### OrganizationCursorPage

```csharp
OrganizationsListOrCursorPage.CreateOrganizationCursorPage(/* values here */);
```
