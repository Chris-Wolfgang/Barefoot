# Settings

This document is the contract for Barefoot's settings registry and for what is bootstrap configuration
instead. It restates ADR 0011, with ADR 0001 §1 (the database options), ADR 0005 (who may read and write
settings; CORS and session lifetimes) and ADR 0012 §3 (`If-Match` on a setting). It adds no decision.

The registry, the codecs, the cache and the store are built (`Core`, `Business`, `Data`); the endpoints and
the Admin screen are not. Each rule names what enforces it and the build phase (DESIGN §13,
phases 0–7) that enforcement arrives with. Points the ADRs leave open are listed in [the gaps note](notes/2026-11-20-convention-gaps.md)
and are marked here as *(open: gap S-n)*.

A **setting** is an operational value an Admin can change without a redeploy. It is defined once in code,
stored in the database, validated, audited, and read through one typed accessor. **Bootstrap configuration**
is what a host needs before or without the database; it lives in `appsettings` and is not a setting.

## The registry

A setting is a typed key: `SettingKey<T>`, declared as a `static readonly` field in `Core`. Each key carries:

| Member | Meaning |
|---|---|
| name | lower-case dotted, for example `run.lease_seconds`; validated at construction |
| default | used when no row is stored |
| description | one line |
| `Validator` | optional; rejects a value the type alone cannot |
| `RequiresRestart` | the Settings page shows a banner until the API restarts. No key in the initial registry sets it: all of them are read per use |

- There are no string overloads anywhere. Code names a key by its field.
- One `SettingRegistry` collects every key at startup and rejects duplicates.
- A key is added **with the code that reads it**, never ahead of it.
- Scope is global. There is no per-site, per-zone or per-user cascade. Per-user preferences (time zone,
  default occupancy) live on `AppUser`, not in the registry.
- A setting's name is part of the API surface. Renaming one is a migration that copies the row.

**Enforced by:** `SettingKey<T>` (name validated at construction) and `SettingRegistry` (duplicates rejected
at startup); `SettingKey<T>` arrives with phase 1, the registry with phase 3; review checklist line: "a new
key ships in the same PR as the code that reads it" (pr-gate skill, phase 0).

## Initial registry

Ten keys: the nine of ADR 0011 §11, and `run.seconds_per_lookup_runs`, the owner's decision on Barefoot#812 (2026-12-19). Defaults and validators are those of ADR 0011 §10–§11, plus the two lower bounds the keys in `Core` add where the ADR states none (`run.politeness_jitter_ms`, `vocab.stale_after_runs`) and the refusal of a blank `digest.sender_display_name`.

| Key | Type | Default | Validator | Read by |
|---|---|---|---|---|
| `run.lease_seconds` | integer † | 300 | ≥ 60 | the API, on `claim`; returned to the worker as `leaseExpiresUtc` |
| `run.min_lead_days` | integer † | 4 | 0 to 365 | the API, when it resolves check-in windows; never reaches the worker |
| `run.politeness_delay_ms` | integer † | 2500 | ≥ 1000 | handed to the worker in the run's `worker` block |
| `run.politeness_jitter_ms` | integer † | 750 | ≥ 0 | handed to the worker in the run's `worker` block |
| `run.seconds_per_lookup_runs` | integer | 5 | 1 to 100 | Business, by the search cost preview (`POST /searches/preview`): the seconds per lookup are the worked seconds of this many latest timed runs (over, finished, with some work done) added up, over their lookups added up; fewer runs are averaged when fewer exist, and with none the pause between two lookups plus its random part is used |
| `run.max_active_searches_per_user` | integer † | 5 | ≥ 1 | Business; over the limit is `422 search.active_limit_reached` |
| `digest.sender_display_name` | string † | the product name ("Barefoot Vacation") | not blank | Business, on every digest sent or resent: the name shown with the sender address (`Mail:FromAddress`) |
| `digest.max_recipients_per_owner` | integer † | 5 | 0–20 | Business; an owner over the cap is `422` |
| `vocab.stale_after_runs` | integer † | 6 | ≥ 1 | the search editor: a vocabulary value not seen in this many runs is greyed |
| `results.flight_options_page_size` | integer † | 10 | 1–50 | the flight-options endpoint's page size |

† The ADR gives each key a name, a default and (for six keys) a floor or range. It does not state the CLR
type; the type shown is read from the default *(open: gap S-1)*.

Validators carry floors where a bad value would hammer the booking site or break a screen.

Deliberately **not** in the registry:

| Key | Why not |
|---|---|
| `digest.retention_days` | no purge job is designed; the key arrives with the purge that reads it |
| `ui.disclaimer_version` | the disclaimer text ships with the deploy, so its version is a constant beside the text |
| `database.free_quota_error_numbers` | bootstrap: read exactly when the database cannot be |
| `auth.session_absolute_hours`, `auth.session_idle_minutes` | bootstrap: the web host applies them before anyone is signed in |
| `auth.cors_origins` | bootstrap: the API applies it at start-up, whether or not the database is awake |

**Enforced by:** the validator runs server-side on every write (Business, phase 3; the endpoint, phase 4);
the Business tests of each floor and range (phase 3).

## Storage

- Values are stored as **invariant text** in one table, `Setting`: `Key` (primary key), `Value`,
  `UpdatedUtc`, `UpdatedByUserId`, `Version`.
- `UpdatedByUserId` is the `AppUser` who last changed the value. `GET /settings` returns that person's
  display name as "updated by". ADR 0011 §3 lists the table without it; the owner added the column on
  2026-11-27 (gap S-3).
- A `SettingCodec<T>` per type converts between the value and the text: bool, int, long, double, string,
  `TimeSpan`, `DateTimeOffset`, string lists.
- **A missing row means the default.**
- The table is audited by `Wolfgang.AuditTrail`. Every change names the Admin who made it.
- **No secret is ever a setting.** `GET /settings` and the audit trail both show values. A credential (for
  example the e-mail provider's) is a Key Vault reference in bootstrap configuration.

**Enforced by:** the codec unit tests (arrive with phase 1 or 3, with the codecs) *(open: gap S-2)*;
review checklist line: "no setting holds a secret" (pr-gate skill, phase 0).

## How code reads a setting

- Read **only** through `ISettings`: `GetAsync(SettingKey<T>, CancellationToken)`. It is injected everywhere in `Business` and `Api`.
- No setting is read at type-initialisation time.
- Each API instance keeps a cache. The cache is invalidated by a cheap generation probe: `max(UpdatedUtc)` +
  row count. There is no global row version.
- **The probe runs only on a request**, when the cache is older than 30 seconds. It never runs from a timer:
  a background query would keep the serverless database awake and spend the free allowance.
- A change therefore takes effect **at once** on the instance that wrote it and **within 30 seconds** on
  another instance.
- Tests inject an in-memory `ISettings`.

**Workers do not read the registry.**

- The scraper holds no settings permission. It has no configuration of its own beyond the API address and
  its sign-in.
- `POST /runs` and `POST /runs/resume` return a `worker` block: `politenessDelayMs` and
  `politenessJitterMs`, read from the registry when the call is answered. A resumed run picks up a changed
  value.
- The lease length is the API's alone. `claim` takes no `leaseSeconds`; the API applies `run.lease_seconds`
  and returns `leaseExpiresUtc`.
- `run.min_lead_days` is applied by the API and never sent to the worker.
- `run.seconds_per_lookup_runs` is read by the API for the search cost preview and never sent to the worker.

**Enforced by:** review checklist line: "settings are read through `ISettings`, never from configuration or
a static" (pr-gate skill, phase 0); the Business tests of the cache and its probe, driven by a fake clock
(phase 3); the API contract tests of the `worker` block and of `claim` (phase 4).

## How a setting is changed

| Endpoint | Meaning | Permission |
|---|---|---|
| `GET /settings` | the whole registry | `Permissions.ManageSettings` |
| `GET /settings/{key}` | one setting; `ETag` is its `Version` | `Permissions.ManageSettings` |
| `PUT /settings/{key}` | set the value; `If-Match` required; the validator runs server-side | `Permissions.ManageSettings` |
| `DELETE /settings/{key}` | remove the row = reset to default; `If-Match` required | `Permissions.ManageSettings` |

- Each entry returned carries: key, type, default, description, current value, `Version`, updated-by and
  updated-at *(open: gap S-3)*.
- Only the **Admin** role holds `ManageSettings` (`settings.manage`), which covers reading and changing. No
  service principal does.
- `If-Match` follows [API-CONVENTIONS.md](API-CONVENTIONS.md): missing or `*` is `428`, stale is `412`.

**The first write and reset.**

| Situation | `Version` / `ETag` | Write |
|---|---|---|
| no row stored (the default applies) | `0` / `"0"` | `PUT` with `If-Match: "0"` inserts the row at `Version` 1 |
| two first writes race | — | they race on the primary key; the loser gets `412` |
| a row is stored | its `Version` | `PUT` with `If-Match: "<Version>"` |
| reset | its `Version` | `DELETE` with `If-Match` removes the row; the row count changes, so the cache probe sees it |

**`bf settings`.** `bf` reads and writes settings through the same endpoints: `bf settings list`, `get`,
`set`, `reset` ([BF.md](BF.md)). It signs the Admin in interactively, so the audit trail names that person. No unattended
identity holds Admin rights. `list` writes one line per setting, tab-separated: key, value, default, who
last changed it (`-` for nobody) and the description. `get`, `set` and `reset` write the setting they end
with as `name: value` lines. A change reads the setting first and sends the version it read as `If-Match`;
`reset` of a setting with nothing stored sends nothing. An unknown key (`404`) or a refused value (`422`)
exits 4 (`Usage`); a setting changed by someone else meanwhile (`412`) says their value and exits 10
(`Refused`).

**Enforced by:** the architecture test that every endpoint declares a permission (scanner in phase 0;
endpoints from phase 4); the API contract tests for `428` / `412`, the `"0"` first write and the reset
(phase 4).

## The Admin Settings page

- The page is called **Settings**. It is Admin-only and is the rail's last item. An ordinary user has no
  Settings page; their own preferences are on Profile.
- It lists the registry: each key with its description, an editable value with inline validation, the
  default, and who last changed it.
- An edited row has **Save**. A changed row has **Reset to default**.
- A key with `RequiresRestart` shows a banner until the API restarts.
- A `412` on Save says the row changed elsewhere and offers Reload.
- Below the registry, **What is running**: the web site's and the API's build and contract revision, the
  schema, and when the scraper was last seen.

**Enforced by:** the page-gate test (every routable page is under the gated layout or carries an
`[Authorize]` policy; scanner in phase 0, pages from phase 7); the per-screen Failed-state test and the
accessibility scan of DESIGN §14 (phase 7).

## Bootstrap configuration (not settings)

`appsettings` holds bootstrap keys only. **Anything a host needs before or without the database is bootstrap
by definition.**

| What | Host | Why it is bootstrap |
|---|---|---|
| the connection string (`ConnectionStrings:Barefoot` for the API) | API, `bf-maint` | needed to reach the database at all. The API refuses to start, with the key named, when it is missing, is not a SQL Server connection string or carries a password (`Password` or `PWD`, in any case; the value is never shown: there is no SQL password anywhere, Barefoot#138). `bf-maint` refuses a password too, with exit code 4, except for a SQL Server on this machine (docs/MIGRATE.md), and when a `Database` option below is out of range. Development reads a LocalDB string from `appsettings.Development.json` |
| the `Database` options (table below) | API, `bf-maint` | they govern connecting and retrying |
| Entra tenant and client ids | API, web host, `bf`, `bf-scraper` | needed to validate or acquire a token. The API reads them from the `AzureAd` section in `Auth:Mode` `Entra`: `AzureAd:Instance` (the sign-in authority, `https://login.microsoftonline.com/`), `AzureAd:TenantId`, `AzureAd:ClientId` (the API's app registration) and `AzureAd:Audience` (the audience a token must be issued for, the app registration's application id URI); a missing one stops the API with every missing key named. None is a secret |
| the sign-in mode (`Auth:Mode`: `None`, the default, `Local` or `Entra`) | API | read at start-up, before anyone is signed in. `Local` signs every request in as the seeded Unassigned user, an Admin, until Entra is connected; only a Development environment may use it. `Entra` signs a request in by the Entra token it carries (ADR 0005): the person is its `oid`, their roles its `roles`, and a request without a valid token is `401`. Any other value stops the API with the key named |
| hosting flags (`Hosting:BehindProxy`, `false` by default) | API, web host | applied at start-up. On the web host, when it is `true`, `X-Forwarded-For` and `X-Forwarded-Proto` from the proxy (Container Apps ingress) are honoured; otherwise they are ignored. The API does not read it yet |
| the web UI address (`Barefoot:WebUiBaseUrl`) and the product name (`Barefoot:ProductName`, "Barefoot Vacation" by default) | API | every digest link starts with the address, and the name heads every digest (ADR 0009). The API refuses to start, with the key named, when the address is set but is not an absolute http or https address, or when the name is blank. An address that is not set is refused only when a digest is made, with the key named |
| logging | every host | applied at start-up |
| the CORS allow-list (`Cors:AllowedOrigins`, empty by default) | API | applied at start-up, whether or not the database is awake. The browser never calls the API; the web host does. Each entry is an origin (an http or https scheme, a host and an optional port, nothing after them); the API refuses to start on any other, naming the key and the entry |
| where to ask whether the database is awake (`DatabaseStatus:ResourceId`, not set by default) | API | the Azure resource id of the database (`/subscriptions/…/providers/Microsoft.Sql/servers/…/databases/…`). `GET /system/database` asks Azure Resource Manager for its `status` as the API's managed identity, which needs *Reader* on the database; it never connects to the database, so asking does not wake a paused one (ADR 0001 §5, Barefoot#130). The API refuses to start, with the key named, on a value that names no SQL database. Not set, the status is `NotSet` |
| the API address (`Api:BaseUrl`) | web host | every screen reads through the API (ADR 0002). The web host refuses to start, with the key named, when it is missing or is not an absolute http or https address with no query and no fragment. Development reads a placeholder (`https://api.example.com/`) from `appsettings.Development.json`. In `Auth:Mode` `Entra` it sends the signed-in person's token, acquired on the server (see "The web host's sign-in"); otherwise it sends none |
| session lifetimes (`Session:AbsoluteHours`, 8 by default, and `Session:IdleMinutes`, 30 by default) | web host | applied before any user is signed in; the registry is readable only by a signed-in Admin. The web host refuses to start, with the key named, when either is below 1 or the idle lifetime is longer than the absolute one. They apply in `Auth:Mode` `Entra`: using the site (a page opened, or the pointer, keyboard or touch in an open page) extends the session by the idle lifetime, and nothing extends it past the absolute one, which counts from the sign-in. A page left open is signed out too (see "The web host's sign-in") |
| the mail pickup folder (`Mail:PickupFolder`) | API | for local runs: each message is written there as an `.eml` file instead of being mailed (DESIGN §9). At start-up the API refuses a blank one, or one holding a character no path may hold, naming the key. One that is not set is checked only when a message is handed over, which fails with the key named. It is used only when no mail server (`Smtp:Host`) is set |
| the sender address (`Mail:FromAddress`) | API | the dedicated mailbox every message is from (Barefoot#111); the name shown with it is `digest.sender_display_name`. At start-up the API refuses one that is set but is not one bare e-mail address, naming the key. One that is not set leaves the pickup folder's messages with no `From` line |
| secrets (the e-mail sender's credential) | API | a Key Vault reference; no secret is a setting |
| the mail server (`Smtp:Host`, `Smtp:Port`, 587 by default, `Smtp:TlsMode`: `StartTls`, the default, `SslOnConnect` or `None`, and `Smtp:Username` with `Smtp:Password`) | API | when `Smtp:Host` is set, each message is handed to that server over SMTP (MailKit) instead of the pickup folder, one connection per message (Barefoot#111). At start-up the API refuses, naming the key, a blank host, a port outside 1–65535, an unknown TLS mode, a user name without a password or a password without a user name, a sign-in with `None`, which would send the password in the clear, and a host with no sender address (`Mail:FromAddress`). Each message is from that address, shown with `digest.sender_display_name`. The password is a secret: user-secrets on a developer's machine, a Key Vault reference in Azure |
| the API address and the sign-in | `bf-scraper`, `bf` | the scraper has no other configuration. Service-principal secrets live in user-secrets on the home machine, never in the repository. `bf` reads the address from `Api:BaseUrl` (environment variable `Api__BaseUrl`, or user secrets): one that is set but is not an absolute http or https address stops every verb with exit code 4, and one that is not set stops every verb that calls the API the same way. It warns at start-up of any other key of the `Api` section. Until Entra is connected it sends no token |

The `Database` options section (ADR 0001 §1):

| Option | Default | Why |
|---|---|---|
| `ConnectTimeoutSeconds` | 90 | resume can take 60 s; Microsoft says ≥ 60 |
| `CommandTimeoutSeconds` | 60 | the free tier is slow on first touch after resume |
| `MaxRetryCount` | 8 | with a 20 s cap ≈ 2 min of transient-error retries |
| `MaxRetryDelaySeconds` | 20 | |
| `AdditionalTransientErrorNumbers` | `[4060]` | "cannot open database" appears on some resume paths |
| `FreeQuotaErrorNumbers` | `[42119]` | community-reported, unverified; a wrong guess costs one configuration change |
| `FreeQuotaMessagePattern` | `monthly free allowance\|free limit` | second signal for the quota state |
| `WarmUpGraceSeconds` | 2 | how long a UI waits before showing "Warming up" |

`FreeQuotaErrorNumbers` and `FreeQuotaMessagePattern` stay here because they are read exactly when the
database cannot be. The SQLite test path never sees these options.

Key names other than `Hosting:BehindProxy` and the `Database` options are not fixed by an ADR
*(open: gap S-4)*.

### The web host's sign-in

The web host reads `Auth:Mode` too, with the API's names, and checks it when it starts (ADR 0005):

- `None` (the default) and `Local` sign nobody in and send the API no token; `Local` only in a Development
  environment. Any other value stops the web host with the key named.
- `Entra` signs each person in with OIDC (`Microsoft.Identity.Web`) and keeps a server-side session cookie
  (HTTP-only, secure). Every page needs a signed-in person, except the site's own sign-in page
  (`/sign-in`, with its stylesheet and `/authentication/sign-in`, which leads to Entra) and the health
  probe. A person who is not signed in sees that page first, and lands on the page they asked for after
  signing in. The API token is
  acquired on the server for the API's delegated scope `Api:Scope` and sent by the API client; it never
  reaches browser script. Tokens are cached **in memory**, so the free database is never woken for them;
  after a restart (scale to zero) the session cookie is dropped and the person goes straight to Entra, not
  to the sign-in page; it signs them in again without a prompt while their Entra session lasts. The web
  host refuses to start, naming the keys, when
  `AzureAd:Instance`, `AzureAd:TenantId`, `AzureAd:ClientId` or `Api:Scope` is missing.
  Each sign-in is recorded by the API (`POST /users/me/sign-in`), which creates the person's row the first
  time. The sign-in waits for that for at most 2 seconds, so a sleeping database never holds it up: the call
  goes on by itself, and when it fails, the person's next request after a minute starts it again.
  An open page can outlive its session. When the API is next called and the session is past its absolute
  lifetime, no token can be had without a prompt, or the API answers `401` (as after Sign out everywhere),
  the web host ends the session and loads the page again, so the person signs in and is back on it
  (straight through Entra when only the token was lost, otherwise from the sign-in page). A
  session less than 5 minutes old is not replaced by itself: the page says so and offers Sign in again.
  A page nobody uses for `Session:IdleMinutes` is signed out by the web host, which keeps the time itself: it
  ends the session, takes the page off the screen and leads to the sign-in page, which brings the person back
  to that address. What was not saved is lost, so the page warns 2 minutes before (half the lifetime when that
  is shorter), with a button to stay. All open pages of one session count as one. The browser reports use at
  most once a minute, which also renews the cookie; a timer, a reconnect and a page that loads itself again
  are not use. None of this calls the API, so the free database is never woken for it.

The web host proves itself to Entra with no secret in Azure. `appsettings.json` names its **managed
identity** as the credential (`AzureAd:ClientCredentials:0:SourceType` = `SignedAssertionFromManagedIdentity`),
which needs a federated identity credential for that identity on the web host's app registration. For a
user-assigned identity set `AzureAd__ClientCredentials__0__ManagedIdentityClientId` on the Container App.
On a developer's machine `appsettings.Development.json` switches the source to `ClientSecret`, and the
secret lives in user-secrets:

```
dotnet user-secrets --project src/Wolfgang.Barefoot.Web set "AzureAd:ClientCredentials:0:ClientSecret" "<secret>"
```

The sign-in endpoints (`/authentication/sign-in`, `/signin-oidc`, `/signout-callback-oidc` and the header's
`/authentication/sign-out`) are never response-compressed (BREACH): the web host enables no response
compression at all.

### Unknown keys warn at start-up

An unknown key under the application's configuration section produces a start-up warning. A value typed
into `appsettings` by mistake cannot hide there: it is either a known bootstrap key or it is reported.

The API checks the sections it binds: `Barefoot`, `Database`, `Mail`, `Smtp` and `Cors`. A key under one of them that
no option reads is logged as a warning, by its full path, when the API starts; it does not stop the API.

`bf-maint` checks its `Database` section before it runs any verb. It reads only `FreeQuotaErrorNumbers` and
`FreeQuotaMessagePattern` there (its connection options are fixed; docs/MIGRATE.md), so any other key is
logged as a warning by its full path. A free-allowance setting that is not valid stops every verb with
`Usage` (4), even one that never opens the database.

**Enforced by:** the start-up check that logs the warning (`UnknownConfigurationKeys` in the API,
`MaintenanceConfiguration` in `bf-maint`), with tests that an unknown key is reported and a known one, in any
case, is not.

## Adding a setting

1. Confirm it is not bootstrap: can the host read it from the database at the moment it needs it? If not, it
   is bootstrap configuration.
2. Confirm it is not a secret.
3. Declare the `SettingKey<T>` in `Core`: lower-case dotted name, default, one-line description.
4. Add a `Validator` if a bad value would hammer the booking site or break a screen.
5. Read it through `ISettings.Get(key)` at the point of use, in the same PR.
6. If a worker needs the value, the API hands it over in a response; the worker does not read the registry.
7. Add the key to the table in this document.
