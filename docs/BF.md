# bf

This document is the operator contract for `bf` (`Wolfgang.Barefoot.Admin`): the verbs `version`,
`send-digests`, `settings`, `digests status` and `search list`. It describes what the code does today. It
restates ADR 0007 (the three hosts and the shared `ExitCode` enum), ADR 0010 §8 (the contract check), ADR 0006
(digests), ADR 0011 (settings), ADR 0012 §5 (paging) and ADR 0005 (identity). It adds no decision.

Its operator twin is the site page [Use the bf tool](../docfx_project/docs/use-the-bf-tool.md) (ADR 0013 §3).
When one changes, change the other in the same pull request.

## What it is

- `bf` is the command-line client of the API: each verb asks the API to do one thing, or to list something.
- It reaches the database only through the API (ADR 0002). It never opens a database connection.
- It depends on `ApiClient`, never on `Data`. Schema work belongs to `bf-maint` ([MIGRATE.md](MIGRATE.md)).
- It runs anywhere the API is reachable over HTTPS.

## Configuration

- The API's address is the configuration key `Api:BaseUrl`: the environment variable `Api__BaseUrl`, or a
  user secret (`UserSecretsId` `wolfgang-barefoot-admin`). There is no command-line flag for it.
- The address must be an absolute `http` or `https` address with no query and no fragment, such as
  `https://api.example.com/`. A missing trailing `/` is added.
- An address that is set but not valid stops every verb, `version` too, with `Usage` (4).
- An address that is not set stops only the verbs that call the API, with `Usage` (4). `bf version` still
  answers.
- `bf` reads no other key. Any other key under `Api` is logged as a warning by its full path and ignored.

### Sign-in

There is none today. `bf` sends no token. The API signs requests in without a token only in its `Auth:Mode`
`Local`, which signs every request in as the seeded "Unassigned" user with the Admin role. `Local` is for
development only. With `Auth:Mode` `None`, or `Entra` (which needs an Entra token `bf` cannot get yet), every
verb that needs a caller gets `401` and exits `Failed` (1). Entra sign-in for `bf` arrives later (ADR 0005;
see [Not yet](#not-yet)).

## The contract check

Before every verb that calls the API, `bf` asks `GET /version` which contract revision the API serves. When
it is not the revision this build was built for, `bf` writes one line on stderr saying whether the API is
older or newer, runs nothing, and exits `VersionMismatch` (5). `bf version` is the one verb that calls
nothing, so it answers when the API is out of step.

## Verbs

| Verb | Does |
|---|---|
| `bf version` | shows this build and the contract revision it was built for; calls nothing |
| `bf send-digests --run <id>` | mails every digest of the run that is still pending |
| `bf settings list` | lists every setting |
| `bf settings get <key>` | shows one setting |
| `bf settings set <key> <value>` | changes one setting's value |
| `bf settings reset <key>` | returns one setting to its default |
| `bf digests status [--run <id>]` | lists every digest delivery and where it stands |
| `bf search list [--owner <id>]` | lists the stored searches |

Every `<id>` is a GUID. A value that is not one exits `Usage` (4).

### `version`

stdout carries two lines: `bf <build>` and `contract <name> revision <n>`. It exits `Ok` (0).

### `send-digests --run <id>`

- Calls `POST /runs/{id}/digests/send`. The API mails each delivery of the run that is still pending.
- Safe to run again: the API sends only pending deliveries, so nothing is sent twice (ADR 0006).
- stdout carries two lines: `sent: <n>` and `failed: <n>`.
- Exits `Ok` (0) when nothing failed, also when nothing was pending. Exits `Partial` (2) when some were
  sent and some failed. Exits `Failed` (1) when every one tried failed.
- `--run` is required. The API needs the `SendDigests` permission (Admin or `DigestSender`).

### `settings list | get | set | reset`

These call the same endpoints as the Settings page ([SETTINGS.md](SETTINGS.md)). The API needs the Admin
role.

- `list` writes one line per setting, tab-separated: key, value, default, who last changed it (`-` for
  nobody) and the description.
- `get <key>` writes the setting as `name: value` lines: `key`, `value`, `default`, `type`, `description`,
  `version`, `requires-restart` (`true` or `false`), `updated-by` and `updated-at` (ISO 8601). A field with
  nothing in it reads `-`.
- `set <key> <value>` reads the setting, then sends the change with the version it read as `If-Match`. The
  value is invariant text, such as `300` or `true`; the API checks it against the setting's limits. It
  writes the setting as `get` does.
- `reset <key>` reads the setting, then removes the stored value with the version it read as `If-Match`.
  A setting with nothing stored (version 0) already has its default: `bf` sends nothing. It writes the
  setting as it is after the reset.

| The API answers | `bf` writes on stderr | Exit code |
|---|---|---|
| the setting | nothing (the setting goes to stdout) | `Ok` (0) |
| `404`: no such key | the API's detail | `Usage` (4) |
| `422`: the value is refused | the API's detail | `Usage` (4) |
| `412`: someone changed it after `bf` read it | who changed it and its value now; nothing was changed | `Refused` (10) |

After a `412`, run the command again to change the setting.

### `digests status [--run <id>]`

- Calls `GET /digests` and reads every page, 200 rows a call.
- Writes one line per delivery, tab-separated: id, run, search, status, attempts, stored at, sent at and
  address. Times are ISO 8601; a delivery never sent reads `-`.
- `--run <id>` lists only that run's deliveries. Without it, every run's are listed.
- It reports and does not judge. A pending or failed delivery is a line like any other, and the verb exits
  `Ok` (0) once the whole list is written. `send-digests` is the step whose exit code says whether mail
  went out.
- The API needs the `ManageAnyUser` permission, which only Admin holds.

### `search list [--owner <id>]`

- Calls `GET /searches` and reads every page, 200 rows a call.
- Writes one line per search, tab-separated: id, owner, status, brand and name.
- `--owner <id>` lists only that user's searches. Without it, every owner's are listed.
- What the caller sees is the API's choice: an Admin sees every owner's searches; a caller without the role
  sees only their own.
- It exits `Ok` (0) once the whole list is written.

## Exit codes

`bf` uses the shared `ExitCode` enum ([EXIT-CODES.md](EXIT-CODES.md)). These are the codes it ends with.

| Code | Name | When `bf` ends with it |
|---|---|---|
| 0 | `Ok` | the verb is done |
| 1 | `Failed` | `send-digests` sent none of the digests it tried; the API answered with an error `bf` does not map, such as `401` or `403`; an exception nothing handled |
| 2 | `Partial` | `send-digests` sent some digests and some failed |
| 4 | `Usage` | bad arguments; `Api:BaseUrl` not valid, or not set for a verb that calls the API; a settings key the API does not know, or a value it refuses |
| 5 | `VersionMismatch` | the API serves another contract revision |
| 7 | `ApiUnavailable` | the API could not be reached, or did not answer in time, within the retry budget; or a gateway answered for it: a `502`, a `504`, or a `503` with no Barefoot problem |
| 8 | `DatabaseUnavailable` | the API answered `503`: the database is waking or cannot be reached |
| 9 | `QuotaExhausted` | the API answered `503`: the monthly free database allowance is used up |
| 10 | `Refused` | the API answered `503`: the database is newer than the API; or a setting was changed by someone else meanwhile |
| 11 | `MissingMigration` | the API answered `503`: the database is behind the API. Run `bf-maint migrate` |

`bf` does not use 3 or 6. For 5, 7, 8, 9, 10 and 11, `bf` writes the reason as one line on stderr.
For 9 that line is the sentence `bf-maint` prints too (ADR 0001 §3):

```text
Monthly free database allowance used up. The database is paused until 1 December 2026 00:00 UTC (7:00 PM 30 November, local time).
```

The instant is the one in the answer's `Retry-After` header. When the answer has none, `bf` names
00:00 UTC on the first day of the next month by its own clock, the same rule the API uses.

## Output and logging

- **stdout** carries only the verb's own output, culture-invariant, so it stays parseable.
- Logs go to **stderr and a rolling file** under the user's local application data:
  `Barefoot/logs/bf-yyyyMMdd.log`, one file a day in UTC, the newest 90 kept. The file takes Information
  and above, stderr Warning and above, as for `bf-maint` (ADR 0016).
- The file also gets the command line, every line the tool wrote to stderr, and the exit code.
- An exception nothing handled is one line on stderr, the stack trace in the file only, and exit code
  `Failed` (1).

## Examples

```bash
export Api__BaseUrl=https://api.example.com/
bf version
bf send-digests --run <run-id>
bf digests status --run <run-id>
bf settings get run.lease_seconds
bf settings set run.lease_seconds 300
bf settings reset run.lease_seconds
bf search list --owner <user-id>
```

## Not yet

- **Sign-in.** ADR 0005 has `bf` run by hand sign the person in interactively, so the audit trail names
  them, and the scheduled `bf send-digests` run as the `DigestSender` service principal. Neither is built:
  `bf` sends no token.
- **The scheduled job's run id.** `send-digests` needs `--run <id>`. How the scheduled job hands it the id
  of the run it just finished is open (issue #801).
- **`digests status` for `DigestSender`.** ADR 0005 lets `DigestSender` read delivery status, but
  `GET /digests` needs `ManageAnyUser`, which only Admin holds. Today `bf digests status` needs Admin.
