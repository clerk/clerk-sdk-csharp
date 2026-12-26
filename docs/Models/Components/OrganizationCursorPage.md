# OrganizationCursorPage

A page of organizations from `GET /v1/organizations` with `pagination=cursor`.


## Fields

| Field                                                                                   | Type                                                                                    | Required                                                                                | Description                                                                             |
| --------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| `Data`                                                                                  | List<[Organization](../../Models/Components/Organization.md)>                           | :heavy_check_mark:                                                                      | N/A                                                                                     |
| `Cursor`                                                                                | [OrganizationCursorPageCursor](../../Models/Components/OrganizationCursorPageCursor.md) | :heavy_check_mark:                                                                      | Cursor information for pagination.                                                      |