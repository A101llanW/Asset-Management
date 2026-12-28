# .NET 11 migration spike — Asset Management

This document records decisions and constraints for moving **AssetManagementModule.sln** from .NET Framework 4.0 (ASP.NET MVC 3) to **.NET 11** (`net11.0`). It is the playbook for the long-lived integration branch [`net11`](https://github.com/A101llanW/Asset-Management/tree/net11).

## Targets

| Item | Value |
| --- | --- |
| Target framework | `net11.0` |
| .NET SDK | **11.0.1** (pin in CI and local `global.json` when introduced) |
| Web stack | ASP.NET Core MVC (SDK-style `Microsoft.NET.Sdk.Web`) |
| SQL client | **Microsoft.Data.SqlClient** (replace `System.Data.SqlClient`; ADO.NET only, no EF) |
| Windows hosting | **In-process IIS** via ASP.NET Core Module (ANCM) and the **.NET 11 Hosting Bundle** |

## Integration branch policy

- All migration pull requests **merge into `net11` only** — not into `main`.
- `main` stays on .NET Framework 4.x until migration work on `net11` is complete, verified, and **nanosoft.africa** is confirmed to support the .NET 11 Hosting Bundle.
- Then perform a **single** merge: `net11` → `main`. Do not land partial migration on `main` before that.

Agents and contributors: open migration PRs with **base branch `net11`**.

## Hosting and deploy (spike conclusions)

- **Publish:** `dotnet publish -c Release` from the SDK-style web project (replacing legacy MSBuild mirror of `src/AssetManagement.Web`).
- **IIS:** Install the [.NET 11 Hosting Bundle](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/) on the Windows server; configure the site with ANCM **in-process** hosting.
- **App pool:** **No Managed Code** (ASP.NET Core runs out-of-process to the CLR pool model used by .NET Framework).
- **Dev URL (current):** HTTP on port 8080 (`http://localhost:8080/nanosoft/Account/Login`) may remain during migration; deploy scripts under `tools/deploy/` will be updated in later PRs.

## Current repository shape (baseline on `main` / start of `net11`)

| Item | Detail |
| --- | --- |
| Solution | `AssetManagementModule.sln` — six projects under `src/` plus two test projects |
| Web | Legacy `src/AssetManagement.Web/AssetManagement.Web.csproj` (MVC 3, `packages.config`) |
| SQL | `System.Data.SqlClient`; no `Encrypt` in Web.config |
| IIS (today) | `tools/deploy/Setup-IisSite.ps1` — CLR v4.0, classic pipeline |
| CI | `.github/workflows/build.yml` — MSBuild + `dotnet test` on net40, SDK 8.0.x |

## Planned conversion order

1. **Domain** → **Application** → **Infrastructure** → **Tests** → **Runner** → **Web** (same layering as today).
2. **System.Web** removals in Application/Infrastructure before web port completes.
3. **Web** last: `Global.asax.cs` → `Program.cs`, Forms auth + `machineKey` → cookie auth + Data Protection, `Web.config` → `appsettings.*.json`.

## System.Web replacement (summary)

| .NET Framework 4 / MVC 3 | .NET 11 target |
| --- | --- |
| `Global.asax.cs` | `Program.cs` + middleware pipeline |
| Forms authentication + `machineKey` | Cookie authentication + Data Protection |
| `Web.config` transforms | `appsettings.{Development,Production}.json` + environment variables |
| `HttpWebRequest` / legacy SMTP | `IHttpClientFactory` / `HttpClient`, MailKit or modern SMTP |

## SQL connection strings (net11 libraries)

Microsoft.Data.SqlClient 6.x defaults omitted `Encrypt` to `true`. Legacy deployments often had implicit encryption off. Infrastructure applies `SqlConnectionStringHelper.ApplyLegacyEncryptDefault` at connection open paths: when the source connection string does not include an `Encrypt=` assignment, the helper sets `Encrypt=false` via `SqlConnectionStringBuilder` only when `ShouldSerialize("Encrypt")` is false (the keyword was not present in the source string). Explicit `Encrypt=true` or `Encrypt=false` in configuration are left unchanged. SQL encryption hardening (`Encrypt=True` by policy) remains a **PQC / post-`main`** concern, not part of `net11` PRs.

## ASP.NET Core web entry (PR 4)

- SDK-style host: `src/AssetManagement.Web.Core` (`Microsoft.NET.Sdk.Web`, `net11.0`) with `Program.cs`, `appsettings.json`, and a routing shell.
- Legacy MVC 3 site remains at `src/AssetManagement.Web` until controller ports (PR 6+).
- IIS publish and ANCM wiring stay in later deploy PRs; `PathBase` in appsettings mirrors the `/nanosoft` virtual directory used in dev today.

## DI and authentication (PR 5)

- **DI:** `AutofacConfig` registrations ported to `AddAssetManagementApplicationServices` (built-in MS.DI, scoped per request). `ConfigurationSqlConnectionFactory` reads `ConnectionStrings:AssetManagement` from configuration.
- **Auth:** Cookie authentication + Data Protection (cookie name `.ASPXAUTH`, 120-minute sliding expiration) mirroring `CurrentUserExtensions`, `AuthTicketHelper`, and `Global.asax` access-token / user-agent checks. Shared ticket helpers live in `AssetManagement.Application.Security`.
- **machineKey:** Production key ring via `DataProtection:KeyPath` — see `dataProtection.config.example` (legacy `machineKey.config.example` remains on the MVC 3 site).
- **Vertical slice:** `/slice/current-user` and `/slice/platform-settings-resolver` prove scoped DI; full MVC controllers/filters remain PR 6+.

## Testing gates (on `net11`)

| Layer | Gate |
| --- | --- |
| Unit (Linux cloud) | `tools/ci/run-cloud-unit-tests.sh` after test projects target `net11.0` |
| Unit (Windows CI) | `dotnet test` on `tests/AssetManagement.Tests` with `setup-dotnet` 11.x |
| E2E | `e2e/` after IIS/deploy scripts target published output |
| Schannel / TLS hybrid | **Out of scope** for `net11` (post-quantum / TLS chain on `main` later) |

## PR sequencing (high level)

Work is split into focused PRs to `net11`: spike and policy (this doc), retarget libraries and SQL client, tests, ASP.NET Core web skeleton, DI/auth, MVC batches, outbound HTTP/email, configuration, database bootstrap, IIS deploy scripts, CI, E2E, cleanup — then `net11` → `main` when hosting is verified.

One concern per PR where possible; each step should compile and run applicable tests.

## Non-goals (explicit)

The following are **not** part of the `net11` migration PR series:

- **Post-quantum cryptography (PQC)** — TLS, certificate, and hybrid Schannel work stays in the separate PQC program after `net11` is merged to `main`.
- **HTTPS binding or URL scheme changes** in migration PRs (Release HTTPS deferral remains until PQC).
- **`Encrypt=True` (or other SQL encryption hardening)** on connection strings in `net11` PRs — deferred to PQC PRs on `main`.
- **Claims about hybrid KEX or crypto policy** in migration PR descriptions.

## References

- Repo agent instructions: [`AGENTS.md`](../../AGENTS.md) — `.NET 11 migration` section.
- Program plan: Project store `plans/asset-management-net11.plan.md` (coordination copy outside the repo).