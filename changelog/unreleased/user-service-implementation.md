type: feature

`UserService` implements `IUserService`: a person signs in, reads and changes their own row, and an Admin lists everyone who has signed in (by name, through an index on `app_user (display_name, oid)`), reads one person and signs them out everywhere.
