type: internal

`Core` has the permissions an endpoint can declare (`Permissions`), the five app roles of ADR 0005 (`AppRoles`), and the one table that maps roles to permissions (`RolePermissions`). An Admin holds every permission; a role the table does not know holds none. No endpoint uses them yet.
