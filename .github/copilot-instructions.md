# Copilot instructions for Barefoot

Barefoot is an application, not a library and not a template. Users save a search over a booking
site (resorts, departure airports, a flexible check-in window, nights, occupancy); Barefoot expands
it into individual lookups, runs them unattended, keeps the results over time and e-mails a digest
per search. What it is and how it is built is in [`docs/DESIGN.md`](../docs/DESIGN.md); the reasons
are the ADRs in [`docs/adr/`](../docs/adr/index.md). Read those before judging a design choice: an
Accepted ADR is the decision, and its text is not rewritten (a dated note may be added).

## Facts

- **.NET 10 only.** Every project targets `net10.0`. There is no multi-targeting and no
  .NET Framework. C#, nullable reference types on, warnings are errors in Release.
- Solution: `Wolfgang.Barefoot.slnx`. Projects are `src/Wolfgang.Barefoot.<Name>`; their tests are
  `tests/Wolfgang.Barefoot.<Name>.Tests.Unit`. Scripts under `scripts/` are PowerShell 7.
- Work lands on `develop` through small, stacked pull requests; `main` is the release branch.
  The whole process is [`docs/DELIVERY-PROCESS.md`](../docs/DELIVERY-PROCESS.md).

## Layering (DESIGN §2)

Everything reaches the database through one Web API; every other process is a client of it. The
one exception is the maintenance tool `bf-maint`, which owns the schema. The project table and the
dependency rules are in DESIGN §2 and are enforced by `tests/Wolfgang.Barefoot.Tests.Architecture`.
In review, flag a change that breaks one of these:

- `Contracts` references no project; `Core` references only `Contracts`; `Core`, `Contracts` and
  `Presentation` reference no framework (no ASP.NET Core, no EF Core, no UI package).
- `Scraper`, `Admin` and `Web` never reference `Data` or an EF Core or database package.
- `Api` never references `Obe`; `Maintenance` never references `ApiClient` or `Obe`.
- Services are registered explicitly; nothing scans an assembly.
- `ToDto()` / `FromDto()` live in `Business`, `ToEntity()` / `FromEntity()` in `Data`.

## Conventions

Each rule and what enforces it:
[`docs/CODING-CONVENTIONS.md`](../docs/CODING-CONVENTIONS.md),
[`docs/API-CONVENTIONS.md`](../docs/API-CONVENTIONS.md),
[`docs/DATABASE-CONVENTIONS.md`](../docs/DATABASE-CONVENTIONS.md). The ones a review meets most:

- Allman braces; file-scoped namespaces; four spaces; three blank lines between members.
- A multi-line argument list has `(` and `)` on their own lines, one argument per line. A method
  chain puts every call on its own line, the receiver alone on the first.
- Time is a UTC `DateTimeOffset`; the clock is an injected `TimeProvider`. No `DateTime` on a
  public surface, and no test reads the real clock.
- Typed keys (`ErrorCode`, `Permission`, `SettingKey<T>`) instead of magic strings.
- Public members under `src/` have XML documentation.
- No analyzer suppression without a reason next to it, as narrow as possible.
- Nothing in the repository names a real booking-site endpoint, a session identifier or a real
  secret. Examples use `example.com` and made-up names.

## Tests and coverage

- **95 % line coverage on every `src/` assembly, 100 % on every assembly under `tests/`**, gated
  per assembly in `pr.yaml`. A line of test code that no test runs is dead and is deleted.
- A test is named `MethodUnderTest_when_condition_expected_result`.
- xUnit's own assertions; no assertion or mocking library. Test doubles live in
  `tests/Wolfgang.Barefoot.TestKit`, never in a test project.
- An existing assertion is not weakened or removed to make a build pass.
- Every `.Tests.Unit` project has a `stryker-config.json` with a break threshold; the floor is
  raised, never lowered.

## Pull requests

- **Protected files go alone.** The files that decide what CI checks (the workflows, analyzer and
  build configuration, the coverage and secrets-scan settings, the CI tool manifest, the
  `stryker-config.json` files and the CI scripts; the list is in DELIVERY-PROCESS, "Protected
  files") are changed in a pull request that changes nothing else. `Protected Files Guard` fails a
  mixed pull request and nothing waives it. A red guard on a mixed pull request means "split it",
  not "bypass it".
- Pull request checks run on `pull_request`, with the pull request's own code and workflow files
  and a read-only token. Only the guard runs on `pull_request_target`, and it checks nothing out.
- A pull request that changes `src/` adds one fragment, `changelog/unreleased/<short-name>.md`
  (`type: breaking|feature|fix|docs|internal|dependencies`, then one sentence a user can read), or
  carries the `no-changelog` label. `CHANGELOG.md` is never edited by hand.
- One concern per pull request. Every action in a workflow is pinned to a commit SHA.
- `pwsh ./scripts/build-pr.ps1` runs the Windows stage locally (build, tests, coverage, DevSkim,
  gitleaks). It does not run InspectCode or the changelog check.
