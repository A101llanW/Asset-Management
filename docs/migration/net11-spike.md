# .NET 11 migration spike — Asset Management

This document records the agreed baseline for moving **AssetManagementModule.sln** from .NET Framework 4.0 (ASP.NET MVC 3) to **.NET 11** with ASP.NET Core MVC. It is the reference for migration pull requests that merge into the long-lived integration branch **`net11`** (not `main`) until the full migration is verified and production hosting supports the .NET 11 Hosting Bundle.

## Tooling pins

| Pin | Value |
| --- | --- |
| Target framework | `net11.0` |
| SDK | **11.0.1** (latest stable .NET 11 at plan time) |
| CI | `actions/setup-dotnet` with `dotnet-version: 11.x` on branch `net11` (wired in a later migration PR) |

Install the **[.NET 11 Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/11.0)** on any Windows IIS host that runs the published ASP.NET Core app. The bundle includes the ASP.NET Core Module (ANCM) for in-process hosting.

## Hosting model (target)

| Today (.NET Framework 4) | Target (.NET 11) |
| --- | --- |
| IIS site + CLR v4.0 app pool | IIS site + app pool **No Managed Code** |
| MSBuild publish / xcopy of `AssetManagement.Web` | `dotnet publish -c Release` + ANCM |
| HTTP on port 8080 (dev) | HTTP may remain until post-quantum work; see non-goals |

**In-process IIS** is the default ASP.NET Core hosting model on Windows: the worker process loads the published assembly via ANCM inside the IIS worker process (w3wp), without a separate out-of-process dotnet.exe front door unless we explicitly choose one later.

## Integration branch policy

| Item | Policy |
| --- | --- |
| Integration branch | `net11` (created from `main`; tracks full migration) |
| Migration PR base | **`net11` only** — do not open migration PRs against `main` |
| Feature branches | `cursor/*`, `feat/net11-*`, or similar; one concern per PR where practical |
| `main` updates | Single merge **`net11` → `main`** only after the migration plan is complete and **nanosoft.africa** (or target production) is confirmed to run the .NET 11 Hosting Bundle |

Day-to-day fixes on the legacy stack may still use feature branches → `main` per existing repo rules until `net11` is merged.

## Current repository shape (starting point)

| Item | Detail |
| --- | --- |
| Solution | `AssetManagementModule.sln` — projects under `src/` + test projects |
| Web | Legacy `src/AssetManagement.Web/` (MVC 3, `packages.config`) |
| SQL client | `System.Data.SqlClient` (migrate to **Microsoft.Data.SqlClient** on net11) |
| CI on `main` | `.github/workflows/build.yml` — MSBuild + dotnet test net40 |

Conversion order (planned): **Domain → Application → Infrastructure → Tests → Runner → Web**.

## System.Web replacement (high level)

| Framework 4 / MVC 3 | .NET 11 target |
| --- | --- |
| `Global.asax.cs` | `Program.cs` + middleware pipeline |
| Forms auth + `machineKey` | Cookie authentication + Data Protection |
| `Web.config` transforms | `appsettings.{Environment}.json` + environment variables |
| `HttpWebRequest` / legacy SMTP | `IHttpClientFactory` / `HttpClient` + MailKit (or modern SMTP) |

Data access stays **ADO.NET** (script-based SQL in Infrastructure); do **not** introduce EF Core for this app unless explicitly scoped.

## Non-goals for migration PRs (branch `net11`)

These belong to **post-quantum cryptography** work on `main` **after** both products have merged `net11` → `main` and are running on .NET 11:

- **No PQC / hybrid TLS** changes (e.g. Schannel X25519MLKEM768 validation, custom KEM or signatures in C#).
- **No IIS HTTPS binding** changes, forced HTTPS redirects, or HSTS as part of net11 migration PRs.
- **No `Encrypt=True`** (or other SQL TLS hardening) on connection strings in net11 migration PRs.
- **No BouncyCastle** or hand-rolled crypto libraries for TLS or certificates.

Outbound TLS and SQL encryption hardening are sequenced in the project **PQC readiness** plan after the platform upgrade.

## Verification matrix (target)

| Layer | Gate |
| --- | --- |
| Unit tests (Linux cloud) | `tools/ci/run-cloud-unit-tests.sh` on `net11` after test projects retarget |
| Unit tests (Windows CI) | `dotnet test tests/AssetManagement.Tests` with SDK 11.x |
| Web / IIS | Windows host with Hosting Bundle; deploy scripts updated in later PRs |
| E2E | `e2e/` after start-app and Playwright target published URL |
| Schannel hybrid / HTTPS | Deferred to PQC phase on `main` |

## Related plans

- Repo migration breakdown: see Project store `plans/asset-management-net11.plan.md`.
- Cross-product sequencing (.NET 11 then PQC): `plans/dotnet11-then-pqc.plan.md`.