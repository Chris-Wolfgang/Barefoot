# Migrate the schema

`bf-maint` creates and upgrades the Barefoot database schema. It is the only way the schema changes:
the API never migrates, and it cannot, because its identity may only read and write rows. Run
`bf-maint` from an administrator's machine. It connects, does its work and disconnects.

## Before you start

- **The database must exist.** `bf-maint` fills an empty database; it never creates one, so a mistyped
  name cannot leave a stray database behind. A database that does not exist is reported the same way as
  one that cannot be reached (exit code 8).
- **Give it the connection string** in the environment variable `ConnectionStrings__Barefoot` (or, on a
  developer's machine, the user secret `ConnectionStrings:Barefoot`). There is no command-line option
  for it. Use `Authentication=Active Directory Default`: you sign in as yourself, and there is no SQL
  password anywhere. Without a connection string the tool stops with exit code 4 and opens nothing.
- **On Azure, allow your IP.** The Azure SQL server admits only the addresses on its firewall rules. Home
  IPs change, so update the rule (`az sql server firewall-rule update`) before you migrate, or when the
  tool says it cannot reach the database.
- **Disconnect every other tool.** An open SSMS, Azure Data Studio or `sqlcmd` session keeps a serverless
  database awake and spends its monthly free allowance.

## Upgrade an installation

1. Update the firewall rule if your IP changed.
2. `bf-maint migrate --status` — compare the version the database is at with the one this build expects.
3. `bf-maint migrate` — apply every pending migration and give the API its database roles.
4. Deploy the matching API build.

A paused database is fine: the tool waits for it to resume before it starts.

## Check the version: `bf-maint migrate --status`

Reads the schema version and changes nothing. It prints five lines: `current:`, `expected:`, `state:`,
`pending:` (the migrations this build ships and the database lacks) and `unknown:` (the migrations the
database holds and this build does not ship). An empty list reads `none`.

| The database is | Exit code |
|---|---|
| at the version this build expects | 0 |
| behind this build: a migration is pending | 11 |
| newer than this build | 10 |

## Apply migrations: `bf-maint migrate`

Moves the database to the latest migration this build ships. With `--to <migration>` it moves to that
migration instead, up or down: you name where the database should end up, never a direction. The target
can be a migration's id, its name, an unambiguous prefix, or `0` for an empty schema.

| The database is | What happens | Exit code |
|---|---|---|
| behind the target | applies the migrations up to it, oldest first | 0 |
| at the target | nothing changes | 0 |
| ahead of the target, and rolling back loses no data | rolls back the later migrations, newest first | 0 |
| ahead of the target, and rolling back would lose data | names each step that loses data and changes nothing, unless you add `--confirm-data-loss` | 6 |
| newer than this build | changes nothing, whatever the target | 10 |
| holding a gap: a migration is not applied but a later one is | changes nothing and names the missing ones | 10 |

On success it prints five lines: `direction:` (`up`, `down` or `none`), `applied:`, `reverted:`,
`current:` and `roles:`.

When the run ends on the latest migration the tool also grants the API its database roles, so a fresh
database is ready for the API after one command; `roles:` then reads `granted`, or
`skipped (not Azure SQL Database)` on a local SQL Server. When it ends on an older migration it reads
`not run`. If the grant fails the migrations stay applied and the tool exits 1: fix the cause and run
`bf-maint grant-roles`, which is safe to run again at any time.

A rollback loses data when it drops a table or a column, narrows a column, deletes seeded rows or runs
raw SQL. **Restoring a backup is the primary way back**; a rollback with `--to` is for when you know
what it removes.

## Review the SQL first: `bf-maint migrate --script`

```bash
bf-maint migrate --script --output upgrade.sql
bf-maint migrate --script --from <migration> --to <migration> --output step.sql
```

Writes the SQL to the `--output` file instead of running it, replacing the file if it exists. It opens
no connection and needs no connection string. The range is `--from` (default `0`, an empty schema) to
`--to` (default the latest migration). It prints the file's full path, the direction and the migrations
the script covers.

A script that rolls back starts with a comment naming each step that loses data, and needs
`--confirm-data-loss` like a rollback does. Run the script with `sqlcmd` or SSMS: it uses `GO` batches,
and it sets `QUOTED_IDENTIFIER` on itself, which the schema's filtered indexes need.

## The other verbs

| Command | Does |
|---|---|
| `bf-maint grant-roles` | creates the API's database user, `barefoot-api`, with read and write roles. Changes nothing when already done. Skipped on a server that is not Azure SQL Database |
| `bf-maint verify-schema` | compares the live tables, columns, keys, indexes and foreign keys with what this build expects, including the binary collation of the case-sensitive columns, prints `differences: <n>` and one line per difference on stderr. Changes nothing. Exits 0 when they match, 1 when they do not |
| `bf-maint assign-owner <oid>` | run once, after sign-in works: moves everything created before then by the placeholder "Unassigned" user to the user `<oid>`, who must have signed in once |

## Exit codes

| Code | Means | What to do |
|---|---|---|
| 0 | done | nothing |
| 1 | the command failed | read the line on stderr and the log file |
| 4 | bad arguments or configuration, or no connection string | correct the command or the setting |
| 6 | a rollback would lose data | check the named steps, then add `--confirm-data-loss`, or restore a backup instead |
| 8 | the database cannot be reached, or does not exist | check the firewall rule, the server name and that the database exists |
| 9 | the database's monthly free allowance is used up | wait for the reset at 00:00 UTC on the first day of next month; the message gives the time |
| 10 | the tool will not act: the database is newer than this build, or its migrations have a gap; or `assign-owner` was given a user who has not signed in once, the "Unassigned" user itself, or a user who already has a search or recipient of the same name | for a newer database or a gap: deploy the matching build, or restore a backup. For `assign-owner`: read the line on stderr, then have the user sign in once, give another `<oid>`, or resolve each named collision |
| 11 | the database is behind this build: `--status` found it so, or `verify-schema` or `assign-owner` will not work on it | run `bf-maint migrate` |

The full list, shared by every Barefoot tool, is in
[EXIT-CODES.md](https://github.com/Chris-Wolfgang/barefoot/blob/main/docs/EXIT-CODES.md).

## Output and logs

Standard output carries only the command's result, so it can be read by a script. Warnings and errors
go to standard error. A log file is kept per day, the newest 90, under your local application data
folder: `Barefoot/logs/bf-maint-yyyyMMdd.log`. It holds the command line, everything written to standard
error, the exit code, and the stack trace of any unexpected failure.

---

This page is the operator's twin of
[MIGRATE.md](https://github.com/Chris-Wolfgang/barefoot/blob/main/docs/MIGRATE.md), which is the
contract for the same tool. When one changes, change the other in the same pull request.
