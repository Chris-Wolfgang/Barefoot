# Use the bf tool

`bf` is the administrator's command-line tool. Each command asks the Barefoot API to do one thing, such
as send the digests of a run, or to list something, such as the settings. It never opens the database
itself: everything goes through the API, so `bf` runs on any machine that can reach the API over HTTPS.
Creating and upgrading the schema is a different tool, `bf-maint` (see *Migrate the schema*).

## Before you start

- **Tell it where the API is** in the environment variable `Api__BaseUrl` (or, on a developer's
  machine, the user secret `Api:BaseUrl`). There is no command-line option for it. Give an absolute
  `https` or `http` address with no query, such as `https://api.example.com/`; a missing `/` at the
  end is added.
- **An address that is not valid stops every command**, `bf version` too, with exit code 4. An address
  that is not set stops only the commands that call the API, also with exit code 4; `bf version` still
  answers.
- **`bf` reads no other setting.** Any other key under `Api` is logged as a warning, by its full name, and
  ignored, so a misspelt key shows up in the log.

### Signing in

There is no sign-in yet: `bf` sends no token. The API accepts its requests only when it runs with
`Auth:Mode` set to `Local`, which treats every request as the seeded "Unassigned" user with the Admin
role. `Local` is for development only. With `Auth:Mode` `None`, or `Entra` (which needs a Microsoft Entra
token that `bf` cannot get yet), every command that needs a caller is refused (`401`) and exits 1. Signing
in with Microsoft Entra comes later.

## Check that bf and the API match

Before every command that calls the API, `bf` asks the API which contract revision it serves. When it is
not the one this build of `bf` was built for, `bf` writes one line on standard error saying whether the
API is older or newer, runs nothing, and exits 5. Update whichever side the message names.

`bf version` calls nothing, so it answers even when the API is out of step. It prints two lines:
`bf <build>` and `contract <name> revision <n>`.

## The commands

| Command | Does |
|---|---|
| `bf version` | shows this build and the contract revision it was built for; calls nothing |
| `bf send-digests --run <id>` | mails every digest of the run that is still waiting to be sent |
| `bf digests status [--run <id>]` | lists every digest delivery and where it stands |
| `bf settings list` | lists every setting |
| `bf settings get <key>` | shows one setting |
| `bf settings set <key> <value>` | changes one setting's value |
| `bf settings reset <key>` | returns one setting to its default |
| `bf search list [--owner <id>]` | lists the stored searches |

Every `<id>` is a GUID; anything else exits 4.

```bash
export Api__BaseUrl=https://api.example.com/
bf version
bf send-digests --run <run-id>
bf digests status --run <run-id>
bf settings set run.lease_seconds 300
bf search list --owner <user-id>
```

## Send the digests: `bf send-digests --run <id>`

Asks the API to mail every digest of the run that has not been sent yet. It is safe to run again: only
digests still waiting are sent, so nobody gets the same digest twice. `--run` is required. It prints two
lines, `sent: <n>` and `failed: <n>`.

| Result | Exit code |
|---|---|
| nothing failed, including a repeat that found nothing waiting | 0 |
| some were sent and some failed | 2 |
| every one tried failed | 1 |

The caller needs the Admin role, or the `DigestSender` role.

## See where the digests stand: `bf digests status [--run <id>]`

Lists every digest delivery, one per line, tab-separated: id, run, search, status, attempts, stored at,
sent at and address. Times are ISO 8601; a delivery never sent shows `-`. With `--run` it lists only that
run's deliveries; without it, every run's.

It reports and does not judge: a waiting or failed delivery is a line like any other, and the command
exits 0 once the whole list is written. The exit code of `bf send-digests` is the one that says whether
mail went out. The caller needs the Admin role.

## Read and change settings: `bf settings`

These do what the web site's Settings page does, and need the Admin role.

- `list` prints one line per setting, tab-separated: key, value, default, who last changed it (`-` for
  nobody) and the description.
- `get <key>` prints the setting as `name: value` lines: `key`, `value`, `default`, `type`,
  `description`, `version`, `requires-restart` (`true` or `false`), `updated-by` and `updated-at`. An
  empty field shows `-`.
- `set <key> <value>` changes the value and prints the setting as `get` does. Write the value plainly,
  such as `300` or `true`; the API checks it against the setting's limits.
- `reset <key>` removes the stored value, so the setting goes back to its default, and prints the
  setting. A setting already at its default is left alone.

| What happens | What `bf` writes on standard error | Exit code |
|---|---|---|
| the command succeeds | nothing (the setting goes to standard output) | 0 |
| the key does not exist | the API's reason | 4 |
| the API refuses the value | the API's reason | 4 |
| someone else changed the setting after `bf` read it | who changed it and its value now; nothing was changed | 10 |

After exit code 10, look at the new value and run the command again if you still want the change.

## List the searches: `bf search list [--owner <id>]`

Lists the stored searches, one per line, tab-separated: id, owner, status, brand and name. With
`--owner` it lists only that user's searches. An Admin sees every owner's searches; anyone else sees
only their own. It exits 0 once the whole list is written.

Long lists are read to the end, however many pages that takes.

## Exit codes

| Code | Means | What to do |
|---|---|---|
| 0 | done | nothing |
| 1 | the command failed: no digest could be sent, the API refused the caller (for example `401` or `403`), or something unexpected | read the line on standard error and the log file |
| 2 | some digests were sent and some failed | run `bf digests status --run <id>`, then `bf send-digests` again |
| 4 | bad arguments; `Api__BaseUrl` not valid or not set; an unknown setting or a refused value | correct the command or the setting |
| 5 | the API serves another contract revision | update `bf` or the API, as the message says |
| 7 | the API could not be reached, or did not answer in time | check the address and that the API is running |
| 8 | the API cannot reach the database, or the database is waking | try again shortly |
| 9 | the database's monthly free allowance is used up | wait for next month's reset; the message gives the time |
| 10 | the database is newer than the API, or a setting was changed by someone else meanwhile | deploy the matching API build, or re-run the settings command |
| 11 | the database is behind the API | run `bf-maint migrate` |

`bf` does not use 3 or 6. The full list, shared by every Barefoot tool, is in
[EXIT-CODES.md](https://github.com/Chris-Wolfgang/barefoot/blob/main/docs/EXIT-CODES.md).

## Output and logs

Standard output carries only the command's result, culture-invariant, so a script can read it. Warnings
and errors go to standard error. A log file is kept per day (UTC), the newest 90, under your local
application data folder: `Barefoot/logs/bf-yyyyMMdd.log`. It holds the command line, everything written
to standard error, the exit code, and the stack trace of any unexpected failure.

## Not yet

- **Signing in.** `bf` will sign in the person running it, so the audit trail names them, and the
  scheduled `bf send-digests` will run as the `DigestSender` service identity. Neither is built yet.
- **The scheduled job's run id.** `bf send-digests` needs `--run <id>`; how the scheduled job passes it
  the run it just finished is still open.
- **`digests status` for `DigestSender`.** Today it needs the Admin role.

---

This page is the operator's twin of
[BF.md](https://github.com/Chris-Wolfgang/barefoot/blob/main/docs/BF.md), which is the contract for the
same tool. When one changes, change the other in the same pull request.
