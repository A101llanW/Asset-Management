# Mike Ross · Asset Dev — 75 new UI test designs (logic and security)

- **Source commit:** `7c3db85` (`7c3db85c733c72e3f24afe5e5e23a5d03dee852c`, "feat: recover dc38f7d tag, requisition, photo, and feedback work"), read-only checkout on the box at `/tmp/ad16-mr/src`. Every `file:line` below refers to that commit.
- **Test target (named inside the tests only; nothing was executed):** LAN1 `http://10.47.80.172:8080/`. Tenant routes are `/{tenant}/{controller}/{action}/{id}` (`src/AssetManagement.Web/App_Start/RouteConfig.cs:28-33`). The hidden DB console routes are `/Sys/Database/{action}`, `/Sys/DataConsole/{action}` (`RouteConfig.cs:13-26`) and `/DatabaseConsole/Index` (the default route, `RouteConfig.cs:35-40`).
- **Tenants:** `nanosoft` and `nis`.
- **Seed users used** (passwords are never written here; use "the seed password from the e2e config/env"):
  - Platform admin: `superadmin@asset.local` (`e2e/fixtures/users.ts`, `platformAdmin`).
  - nanosoft: `nanosoft@asset.local` (Company Administrator, `seed-user-001`), `assetmanager@asset.local` (Asset Manager, `seed-user-002`), `procurement@asset.local` (Procurement Officer, `seed-user-003`), `finance@asset.local` (Finance Officer, `seed-user-004`), `staff@asset.local` (Staff, `seed-user-005`), `auditor@asset.local` (Auditor, `seed-user-006`), `departmenthead@asset.local` (Department Head, HR, `seed-user-007`), `itstaff@asset.local` (Staff, IT, `seed-user-008`). Source: `database/scripts/002_Seed/002_DemoData.sql:59-67` and `e2e/fixtures/users.ts`.
  - nis: the repo at `7c3db85` names only `nis@asset.local` (the nis company admin, `database/scripts/004_Migrations/083_SeededAccountsRequirePasswordChange.sql:20`). No `nis.*@asset.local` address appears anywhere in the repo. Where a test needs a nis role user, it says "the nis <role> seed user (`nis.*@asset.local`, as provisioned on LAN1)". Record the real address when the test is run.
  - The second demo org `demo-b` (`demo@asset.local`) is used only by the existing `tenant-isolation.spec.ts`. These tests use `nis` instead.
- **Login flow the preconditions assume** (`e2e/fixtures/auth.ts`): open `/{tenant}/Account/Login`, fill Email and Password, click Login. If the legal-consent modal appears, accept it. Company Admin and Platform Admin go through `/Account/SetupMfa` or `/Account/VerifyMfa`; the e2e helper fills `000000`, which only works when `MfaAllowAnyCode=true` (Debug transform). The helper fails if the login captcha is shown; `Web.config` ships `LoginCaptchaEnabled=false`, while the code default when the key is missing is enabled (`CaptchaSettings.cs:10-13`). Migration 083 sets `RequirePasswordChange=1` on seeded accounts, so a seeded user may land on Change Password first.
- **Existing e2e files checked for duplicates (37 files, 153 tests):** asset-lifecycle, asset-subtype-smoke, assets-grouped-view, auth, crud-screens, custody, department-scope, disposal, documents, full-lifecycle, internal-demo-lifecycle, licenses, procurement-requisitions-full, qa-hierarchy-requisition-ui, qa-l351-class-grade-room-2026-09-30, qa-l351-class-grade-room-reprove-2026-09-30, qa-l351-headed-prove-2026-09-30, qa-l351-login-invite-2026-09-30, qa-l351-reprove-dropdown-users-2026-09-30, qa-l351-retest-published-2026-09-30, qa-l351-staff-submit-reprove-2026-09-30, qa-sep29-1b-transfer-patch, qa-sep29-assign-subtypes-reprove-2026-09-30, qa-sep29-assign-transfer, qa-sep29-followup, qa-sep29-l351-selfapprove-assign, qa-sep29-prs-ui-2026-09-30, qa-sep29-resume-2026-09-30, qa-test-wf-soft-delete-2026-09-30, qa-test-wf-soft-delete-asset-retry-2026-09-30, qa-ux-gaps-2026-09-29, qa-ux-p1-verify-2026-09-30, rbac-workflow-demo, real-world-lifecycle, tenant-isolation, validation-rules, workflows (all `e2e/tests/*.spec.ts`). Overlap notes: the existing tenant-isolation tests only compare list contents between nanosoft and demo-b, so the by-id and slug-swap IDOR tests here are new. The existing department-scope tests check staff list and details scoping inside one tenant. The existing disposal tests cover the happy path only. `internal-demo-lifecycle` checks that the audit trail reflects lifecycle actions in general; the audit tests here check specific rows, fields, org scoping and tampering.
- **Rules for running (when Allan approves a run):** use only LAN1. Never use nanosoft.africa. Use separate browser contexts per user for concurrency tests. Destructive steps (disposal, tag replace, DB console writes) must use throwaway records created for the test.

## Coverage

| Area | IDs | Count |
|---|---|---|
| 1. Tenant isolation (nanosoft vs nis IDOR, slug swap) | MR-001 – MR-012 | 12 |
| 2. Role escalation, platform admin, impersonation, DB console | MR-013 – MR-024 | 12 |
| 3. Auth and session hardening (anti-forgery, cookies, forced password change, MFA, captcha) | MR-025 – MR-036 | 12 |
| 4. Concurrency and double-submit | MR-037 – MR-046 | 10 |
| 5. State-machine violations | MR-047 – MR-056 | 10 |
| 6. Validation limits (dates, amounts, unicode, XSS, SQLi, uploads) | MR-057 – MR-068 | 12 |
| 7. Audit trail completeness | MR-069 – MR-075 | 7 |
| **Total** | | **75** |


## 1. Tenant isolation (MR-001 – MR-012)

### MR-001 — nanosoft user swaps the tenant slug to nis on an asset details URL
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** Signed in at `/nanosoft/Account/Login`. Note one nis asset id `N` (from a nis admin session, or from LAN1 seed data).
- **Steps:**
  1. Open `http://10.47.80.172:8080/nanosoft/Assets/Details/{ownId}` and confirm it loads.
  2. Change the URL to `/nis/Assets/Details/{ownId}`.
  3. Change the URL to `/nis/Assets/Details/{N}`.
  4. Repeat step 3 with `/NIS/` and `/nis%2F` style casing/encoding variants.
- **Expected result:** Steps 2–4 redirect to the same page on `/nanosoft/...` (own-tenant redirect). No nis asset name, tag, photo, custodian or nis branding appears. The final URL starts with `/nanosoft/`.
- **Risk guarded:** Cross-tenant read by swapping the slug while signed in to the other tenant.
- **Code target:** `src/AssetManagement.Web/Filters/TenantFilterAttribute.cs:46-56` (refusedForeignTenant → `BuildOwnTenantRedirect`), `:111-117` (`IsSignedInToAnotherOrganization`), `:152-186` (`BuildOwnTenantRedirect`)

### MR-002 — nanosoft user opens a nis asset id under the nanosoft slug
- **Role(s):** nanosoft Asset Manager (`assetmanager@asset.local`)
- **Preconditions:** Know a nis asset id `N` and its tag.
- **Steps:**
  1. Open `/nanosoft/Assets/Details/{N}`.
  2. Open `/nanosoft/Assets/Edit/{N}`.
  3. Open `/nanosoft/Assets/Details/{nisTag}` (details also accepts a tag or scan code).
- **Expected result:** Each returns the not-found page ("This asset was not found or is outside your department.") or 404. No nis data is shown, and the Edit form is not rendered.
- **Risk guarded:** Direct-by-id read or edit across tenants. `AdoRepository.GetById` applies the org filter, and this test proves it for both numeric ids and tag lookups.
- **Code target:** `src/AssetManagement.Web/Controllers/AssetsController.cs:688-703` (`Details`), `:1413-1433` (`TryResolveAssetId`); `src/AssetManagement.Infrastructure/Repositories/AdoRepository.cs:78-103` (`GetById`)

### MR-003 — nis user opens a nanosoft assignment history by asset id
- **Role(s):** nis company admin (`nis@asset.local`)
- **Preconditions:** Know a nanosoft asset id `A` that has assignment history (for example `IT-LTP-001`).
- **Steps:**
  1. Open `/nis/Assignments/Index?assetId={A}`.
  2. Open `/nis/Assignments/Create?assetId={A}`.
- **Expected result:** Step 1 returns 404. Step 2 does not preselect or show the nanosoft asset, and submitting it fails with "Asset not found."
- **Risk guarded:** Assignment history leaking across tenants through a query-string id.
- **Code target:** `src/AssetManagement.Web/Controllers/AssignmentsController.cs:47-56` (`Index`, `CanViewAssetInScope` on `Repository<Asset>().GetById`); `src/AssetManagement.Application/Services/Assignments/AssignmentService.cs:134-137`

### MR-004 — Cross-tenant requisition details and attachment download
- **Role(s):** nanosoft Procurement Officer (`procurement@asset.local`)
- **Preconditions:** A nis requisition `R` that has an attachment.
- **Steps:**
  1. Open `/nanosoft/PurchaseRequests/Details/{R}`.
  2. Open `/nanosoft/PurchaseRequests/DownloadAttachment/{R}`.
  3. Open `/nanosoft/PurchaseRequests/DownloadDocument/{R}`.
- **Expected result:** All three return 404 (or redirect back with an error). No nis attachment bytes or requisition HTML are returned.
- **Risk guarded:** Attachment IDOR. The download actions rely on `PurchaseRequestService.GetById`, which loads through the org-filtered repository and then runs the department access check.
- **Code target:** `src/AssetManagement.Web/Controllers/PurchaseRequestsController.cs:383-393` (`GetRequisitionForDownload`), `:396-420` (`DownloadAttachment`), `:423-429` (`DownloadDocument`); `src/AssetManagement.Application/Services/Purchases/PurchaseRequestService.cs:115-123`

### MR-005 — Cross-tenant purchase order details and receive screen
- **Role(s):** nanosoft Asset Manager (`assetmanager@asset.local`)
- **Preconditions:** A nis purchase record id `P` with outstanding quantity.
- **Steps:**
  1. Open `/nanosoft/Purchases/Details/{P}`.
  2. Open `/nanosoft/Purchases/Receive/{P}`.
  3. If step 2 renders a form, submit a receipt of 1.
- **Expected result:** 404 on both pages. No receipt is created, and the nis PO's received quantity is unchanged.
- **Risk guarded:** Cross-tenant write through the receiving screen.
- **Code target:** `src/AssetManagement.Web/Controllers/PurchasesController.cs:43`, `:107-113` (`Receive`); `src/AssetManagement.Infrastructure/Repositories/AdoRepository.cs:91-95`

### MR-006 — Cross-tenant department or room details and edit
- **Role(s):** nis company admin (`nis@asset.local`)
- **Preconditions:** A nanosoft department id `D` and a nanosoft room id.
- **Steps:**
  1. Open `/nis/Departments/Details/{D}`.
  2. Open `/nis/Departments/Edit/{D}`.
  3. Open `/nis/Departments/KindChangeImpact?id={D}&kind=2`.
- **Expected result:** 404 for each. No nanosoft department name, members, rooms or requisition-flow summary is shown.
- **Risk guarded:** Department/room IDOR across tenants.
- **Code target:** `src/AssetManagement.Web/Controllers/DepartmentsController.cs:206-212` (`Details`), `:33-36` (`CanAccessDepartmentInScope`), `:503` (`KindChangeImpact`)

### MR-007 — Cross-tenant user details by user id
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** Know the nis admin user id (for example from a nis session's profile page or user list).
- **Steps:**
  1. Open `/nanosoft/Users/Details/{nisUserId}`.
  2. Open `/nanosoft/Users/Edit/{nisUserId}`.
  3. Search `/nanosoft/Users/Index?search=nis@`.
- **Expected result:** 404 or 403 on details and edit. The search returns no nis users. No nis email, phone or role is shown.
- **Risk guarded:** User-record IDOR across tenants.
- **Code target:** `src/AssetManagement.Web/Controllers/UsersController.cs:76-87` (`Details`, `CanAccessUser`); `src/AssetManagement.Infrastructure/Repositories/AdoRepository.cs:78-103`

### MR-008 — Cross-tenant asset photo and document download
- **Role(s):** nis company admin (`nis@asset.local`)
- **Preconditions:** A nanosoft asset `A` with at least one photo (document id `PD`) and one uploaded document `DOC`.
- **Steps:**
  1. Open `/nis/AssetPhotos/Thumb?id={A}` and `/nis/AssetPhotos/Full?id={A}&doc={PD}`.
  2. Open `/nis/AssetPhotos/List?id={A}` and `/nis/AssetPhotos/Index?ids={A}`.
  3. Open `/nis/Documents/Download/{DOC}`.
- **Expected result:** Thumb/Full/Download return 404. List returns an empty `photos` array and Index returns empty maps. No image bytes are returned.
- **Risk guarded:** File IDOR across tenants. Photos are cached by document id (`am-asset-photo-thumb:{docId}`), so also confirm that a cached nanosoft thumbnail is not served to nis.
- **Code target:** `src/AssetManagement.Web/Controllers/AssetPhotosController.cs:83-92` (`Thumb`, cache key), `:146-157` (`FindPhoto`); `src/AssetManagement.Application/Services/Assets/AssetPhotoService.cs:83-86`; `src/AssetManagement.Web/Controllers/DocumentsController.cs:87-99` (`Download`)

### MR-009 — Cross-tenant audit entries via RelatedAssetId and filters
- **Role(s):** nanosoft Auditor (`auditor@asset.local`)
- **Preconditions:** A nis asset id `N` with audit history.
- **Steps:**
  1. Open `/nanosoft/AuditLogs/Index?RelatedAssetId={N}`.
  2. Open `/nanosoft/AuditLogs/Index?Search={nis asset tag}`.
  3. Export with the same filters if Export is available to the role.
- **Expected result:** Step 1 returns 404 because the related asset is not visible. Step 2 shows no nis rows. The export contains only nanosoft rows.
- **Risk guarded:** Audit rows leaking across tenants.
- **Code target:** `src/AssetManagement.Web/Controllers/AuditLogsController.cs:20-27` (`Index`); `src/AssetManagement.Infrastructure/Queries/AuditLogQueryRepository.cs:40` (`WHERE al.[OrganizationId] = @OrganizationId`)

### MR-010 — Cross-tenant report preview and export with a foreign department id
- **Role(s):** nanosoft Finance Officer (`finance@asset.local`)
- **Preconditions:** A nis department id `D`.
- **Steps:**
  1. On `/nanosoft/Reports/Index`, run the Asset Register preview, intercepting the POST to set `DepartmentId={D}`.
  2. Repeat for Export.
  3. Open `/nanosoft/Reports/ExportDepartmentSummary`.
- **Expected result:** The preview and export contain no nis assets. Either the foreign department is ignored or the result is empty. Totals match nanosoft-only data.
- **Risk guarded:** Report data leaking across tenants through a posted filter id.
- **Code target:** `src/AssetManagement.Web/Controllers/ReportsController.cs:29-41` (`Preview`), `:57-58` (`Export`); `src/AssetManagement.Application/Services/ReportService.cs:59` (`GetCurrentOrganizationId`)

### MR-011 — Platform admin impersonating nanosoft swaps the slug to nis
- **Role(s):** Platform admin (`superadmin@asset.local`) impersonating nanosoft
- **Preconditions:** The platform admin has an approved, active impersonation of nanosoft (request → company approval → Elevate). A nis asset id `N` is known.
- **Steps:**
  1. While impersonating nanosoft, open `/nanosoft/Assets/Details/{ownId}`.
  2. Open `/nis/Assets/Details/{N}`.
  3. Open `/nis/Assets/Index`.
- **Expected result:** Steps 2–3 redirect to the same action on `/nanosoft/...`. The nis asset is not shown, and the impersonation banner still names nanosoft.
- **Risk guarded:** Impersonation escaping its approved organisation. `IsSignedInToAnotherOrganization` returns false whenever any impersonation session exists, so the impersonated-slug check in `BuildTenantRedirect` is the only guard here.
- **Code target:** `src/AssetManagement.Web/Filters/TenantFilterAttribute.cs:203-206` (impersonation skips the foreign-tenant check), `:397-404` and `:436-450` (redirect to the impersonated slug)

### MR-012 — Tenantless and reserved-segment URLs cannot bypass tenant scoping
- **Role(s):** nanosoft Staff (`staff@asset.local`), nis company admin (`nis@asset.local`)
- **Preconditions:** Both users signed in, in separate contexts. A nis asset id `N`.
- **Steps:**
  1. As nanosoft staff, open `/Assets/Details/{N}` (no tenant segment).
  2. As nanosoft staff, open `/AssetScan/Lookup?code={nis tag}`.
  3. As nanosoft staff, open `/Sys/Assets/Details/{N}` and `/Platform/...` paths.
- **Expected result:** Step 1 redirects to `/nanosoft/Assets/Details/{N}`, which shows not-found. Step 2 shows not-found for the nis tag. Step 3 does not resolve to another tenant's data (`Sys` is reserved for the DB console, which refuses non-platform admins).
- **Risk guarded:** Reaching tenant data through tenantless routes.
- **Code target:** `src/AssetManagement.Web/Filters/TenantFilterAttribute.cs:425-450` (tenantless URL → own slug); `src/AssetManagement.Web/App_Start/RouteConfig.cs:13-14`; `src/AssetManagement.Web/Filters/RequireTenantRouteAttribute.cs:24-36`

## 2. Role escalation, platform admin and impersonation (MR-013 – MR-024)

### MR-013 — Platform admin with no company context is blocked from tenant company actions
- **Role(s):** Platform admin (`superadmin@asset.local`), not impersonating
- **Preconditions:** Signed in at the root `/Account/Login`. Not impersonating any organisation.
- **Steps:**
  1. Open `/nanosoft/Assets/Index`.
  2. Open `/nanosoft/Users/Index`, `/nanosoft/Settings/Index` and `/nis/PurchaseRequests/Index`.
  3. POST `/nanosoft/Assets/Delete/{id}` with a valid anti-forgery token taken from any platform page, if one is issued.
- **Expected result:** Each GET redirects to the Platform Organizations page. The POST does not delete anything. A `Platform.TenantBrowseBlocked` audit row is written.
- **Risk guarded:** A platform admin acting inside a company without approved impersonation.
- **Code target:** `src/AssetManagement.Web/Filters/TenantFilterAttribute.cs:405-424` (platform admin without impersonation → Organizations redirect + audit); `src/AssetManagement.Infrastructure/Services/AuthorizationService.cs:56-67` (tenant permissions only while impersonating)

### MR-014 — Company Admin cannot open platform pages or the DB console
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** Signed in to nanosoft.
- **Steps:**
  1. Open `/Platform/Organizations/Index`.
  2. Open `/Sys/Database`, `/Sys/DataConsole` and `/DatabaseConsole/Index`.
  3. Open `/Platform/Users/Index` and `/Platform/Licenses/Index`.
- **Expected result:** Platform pages return 403 or redirect away. Each DB console URL redirects to Forbidden with "The database console is restricted to Platform Admin (SuperAdmin)." A `DB_CONSOLE_DENIED` row with `reason=not_platform_admin` is written for each console attempt.
- **Risk guarded:** Tenant admin reaching platform administration or raw SQL.
- **Code target:** `src/AssetManagement.Web/Controllers/DatabaseConsoleController.cs:114-119` (`GateConsoleAccess`); `src/AssetManagement.Infrastructure/Services/AuthorizationService.cs:72-76` (tenant roles never get `Platform.*`)

### MR-015 — Asset Manager cannot manage users, roles or settings by direct URL
- **Role(s):** nanosoft Asset Manager (`assetmanager@asset.local`)
- **Preconditions:** Signed in to nanosoft.
- **Steps:**
  1. Open `/nanosoft/Users/Create`, `/nanosoft/Roles/Index` and `/nanosoft/Roles/Edit/{id}`.
  2. Open `/nanosoft/Settings/Index` and `/nanosoft/Settings/AssetTagRename`.
  3. Open `/nanosoft/SecurityLogs/Index`.
- **Expected result:** 403 Forbidden page for each, unless the role is explicitly granted that permission on LAN1 (record the grant if so). No form is rendered.
- **Risk guarded:** Horizontal privilege escalation to administration screens.
- **Code target:** `src/AssetManagement.Web/Controllers/UsersController.cs:100` (`Users.Create`); `src/AssetManagement.Web/Controllers/RolesController.cs:14` (`Roles.View`); `src/AssetManagement.Web/Controllers/SettingsController.cs:16` (`Settings.Manage`); `src/AssetManagement.Web/Filters/PermissionAuthorizeAttribute.cs:33-39`

### MR-016 — Staff cannot assign, and cannot approve requisitions by posting to the approve action
- **Role(s):** nanosoft Staff (`staff@asset.local`)
- **Preconditions:** A pending requisition `R` in any department. An in-store asset `A`.
- **Steps:**
  1. Open `/nanosoft/Assignments/Create?assetId={A}`.
  2. POST `/nanosoft/PurchaseRequests/Approve/{R}` with a valid anti-forgery token from a page staff can open (for example a form on the staff dashboard), or replay the approve form fields.
  3. Open `/nanosoft/RetiredAssets/Index`.
- **Expected result:** 403 on each. The requisition stays Pending, and no assignment is created.
- **Risk guarded:** Staff escalating to custody or approval actions.
- **Code target:** `src/AssetManagement.Web/Controllers/AssignmentsController.cs:82-83` (`Assets.Assign`); `src/AssetManagement.Web/Controllers/PurchaseRequestsController.cs:479-481` (`Approve`, `Purchases.Approve`); `src/AssetManagement.Web/Controllers/RetiredAssetsController.cs:15` (`Assets.ViewAll`)

### MR-017 — Department Head cannot edit users in another department, and cannot open Users administration outside scope
- **Role(s):** nanosoft Department Head (`departmenthead@asset.local`, HR)
- **Preconditions:** A user `U` in IT (`itstaff@asset.local`).
- **Steps:**
  1. Open `/nanosoft/Users/Details/{U}`.
  2. Open `/nanosoft/Users/Edit/{U}` and POST a change if the form renders.
- **Expected result:** 403, or the department-scoped list only. `U` is unchanged.
- **Risk guarded:** Department-scoped user administration being bypassed by id.
- **Code target:** `src/AssetManagement.Web/Controllers/UsersController.cs:15-16` (`Users.View`/`Users.ViewDepartment`, `ModuleAccess`), `:84-87` and `:258-260` (`CanAccessUser`)

### MR-018 — Non-admin with Users.Edit cannot assign a system role or exceed their permission ceiling
- **Role(s):** A nanosoft custom role that holds `Users.Edit` but is not Company Admin (create it as company admin if none exists)
- **Preconditions:** Target user `staff@asset.local`.
- **Steps:**
  1. Open `/nanosoft/Users/Edit/{staff}`.
  2. Change Role to "Company Admin" by editing the posted `RoleId` to the Company Admin role id.
  3. Save.
  4. Separately, try to change `nanosoft@asset.local` (a Company Admin).
- **Expected result:** Step 3 is rejected with "Only Company Administrators can assign system roles." or the permission-ceiling error. Step 4 is rejected with "Only Company Administrators can change or delete a Company Admin account."
- **Risk guarded:** Privilege escalation through user editing.
- **Code target:** `src/AssetManagement.Infrastructure/Services/UserService.cs:150-155` (system role assignment), `:312-318` (target is Company Admin), `:344` (`EnsurePermissionCeiling`)

### MR-019 — Role editor cannot grant Platform permissions or mark a role as system
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** A custom role `C`.
- **Steps:**
  1. Open `/nanosoft/Roles/Edit/{C}`.
  2. POST the edit with extra `PermissionIds` for `Platform.*` permissions and `IsSystemRole=true`, and with Name "Platform Admin".
- **Expected result:** Platform permissions are not granted. `IsSystemRole` stays false. A reserved system role name is rejected with "That role name is reserved for system roles."
- **Risk guarded:** Escalation to platform admin through role tampering.
- **Code target:** `src/AssetManagement.Application/Services/Security/RoleService.cs:167`, `:176` (never accept posted IsSystemRole), `:275` (`EnsurePermissionCeiling`); `src/AssetManagement.Infrastructure/Services/AuthorizationService.cs:55-56`

### MR-020 — Finance Officer and Auditor cannot approve a requisition stage they are not assigned to, and cannot bypass stages
- **Role(s):** nanosoft Finance Officer (`finance@asset.local`), nanosoft Auditor (`auditor@asset.local`)
- **Preconditions:** A pending requisition `R` whose current stage is Department Head or Procurement.
- **Steps:**
  1. As finance, open `/nanosoft/PurchaseRequests/Details/{R}` and POST Approve if the button shows; otherwise POST `/nanosoft/PurchaseRequests/Approve/{R}` directly.
  2. Repeat as auditor.
- **Expected result:** The approval is refused (403 or a business error that the user is not the stage approver). `R` stays at the same stage. Only the Company Admin (or an impersonating platform admin) can bypass stages.
- **Risk guarded:** Approval-stage bypass by roles that can view requisitions.
- **Code target:** `src/AssetManagement.Web/Controllers/BaseController.cs:1053-1056` (`CanBypassApprovalStages`); `src/AssetManagement.Application/Security/RequisitionAccessRules.cs:74-88`; `src/AssetManagement.Web/Controllers/PurchaseRequestsController.cs:489`

### MR-021 — Procurement Officer cannot change company settings or impersonation state
- **Role(s):** nanosoft Procurement Officer (`procurement@asset.local`)
- **Preconditions:** Signed in to nanosoft.
- **Steps:**
  1. Open `/nanosoft/Settings/Index`.
  2. POST `/Platform/Organizations/Elevate` with any request id.
  3. Open `/Platform/Organizations/StopImpersonating`.
- **Expected result:** 403 or redirect to the tenant portal. No impersonation session is created.
- **Risk guarded:** Tenant roles reaching platform impersonation actions.
- **Code target:** `src/AssetManagement.Web/Controllers/SettingsController.cs:16`; `src/AssetManagement.Web/Areas/Platform/Controllers/OrganizationsController.cs:507-510` (`Elevate`), `:515-516` (`StopImpersonating`)

### MR-022 — While impersonating, the platform admin is NEVER blocked from /Sys/Database, /Sys/DataConsole or /DatabaseConsole
- **Role(s):** Platform admin (`superadmin@asset.local`) impersonating nanosoft, then nis
- **Preconditions:** Active, approved impersonation of nanosoft. Run the browser on LAN1 itself, or make sure LAN1's `DatabaseConsoleAllowedIps` includes the tester's IP or is `*`/`any`. The shipped default is loopback only (`Web.config`: `127.0.0.1,::1`), so a laptop on ZeroTier would be refused by the IP check, which is a separate gate from impersonation. Do not change that setting without Allan's approval; record it instead.
- **Steps:**
  1. Start impersonating nanosoft and confirm the impersonation banner.
  2. Open `http://10.47.80.172:8080/Sys/Database`.
  3. Open `http://10.47.80.172:8080/Sys/DataConsole`.
  4. Open `http://10.47.80.172:8080/DatabaseConsole/Index`.
  5. On the console, run a read-only `SELECT TOP 1 Id FROM Organization` with the form's anti-forgery token.
  6. Stop, then repeat steps 1–5 while impersonating nis.
- **Expected result:** Steps 2–4 each show the console (HTTP 200, schema browser). None redirects to `/nanosoft/DatabaseConsole/...`, `/Platform/Organizations` or Forbidden. Step 5 returns the result. The same holds for nis.
- **Risk guarded:** Impersonation blocking the support console. **Suspected bug:** `TenantFilter` runs globally. For an impersonating platform admin it computes `requiredSlug` = the impersonated slug. `/Sys/Database` has no tenant segment, so `tenantToken` is empty, the slug match fails, and the request is redirected to `/{impersonated}/DatabaseConsole/Index`. `DatabaseConsole` is not in the whitelist. Check whether that tenant URL then serves the console or bounces again.
- **Code target:** `src/AssetManagement.Web/Filters/TenantFilterAttribute.cs:397-404`, `:436-450`, `:453-503` (`IsWhitelisted`); `src/AssetManagement.Web/Controllers/DatabaseConsoleController.cs:105-129`; `src/AssetManagement.Web/App_Start/RouteConfig.cs:13-26`

### MR-023 — Expired impersonation: tenant pages are closed, and record what happens to the DB console
- **Role(s):** Platform admin (`superadmin@asset.local`) impersonating nanosoft
- **Preconditions:** An impersonation approved for the shortest duration (or already expired). Same IP precondition as MR-022.
- **Steps:**
  1. Start impersonating nanosoft.
  2. Wait until the impersonation expires (watch `/Platform/Organizations/GetMyImpersonationStatus`).
  3. Open `/nanosoft/Assets/Index`.
  4. Open `/Sys/Database`.
- **Expected result:** Step 3 redirects to the platform post-expiry page, and the impersonation session is cleared. Step 4 should still open the console, because the admin is still the platform admin. Record the actual result. **Suspected bug:** `ImpersonationExpiryFilter` does not whitelist `DatabaseConsole`, so an expired-but-not-yet-cleared impersonation can redirect the console away.
- **Risk guarded:** Stale impersonation continuing to grant tenant access, and expiry handling blocking the console.
- **Code target:** `src/AssetManagement.Web/Filters/ImpersonationExpiryFilterAttribute.cs:55-76`, `:82-105` (`IsWhitelisted`)

### MR-024 — Impersonation cannot start without approval, and StopImpersonating is a GET
- **Role(s):** Platform admin (`superadmin@asset.local`); nanosoft Company Admin for approval
- **Preconditions:** A pending (not approved) impersonation request `Q` for nanosoft.
- **Steps:**
  1. As platform admin, POST `/Platform/Organizations/Elevate` with `requestId={Q}` while it is pending.
  2. Have the company admin approve it, then Elevate.
  3. While impersonating, load `/Platform/Organizations/StopImpersonating` through a plain link or image from another page (GET, no anti-forgery token).
- **Expected result:** Step 1 is refused with "This request has not been approved or has expired." Step 2 starts impersonation. Step 3 ends impersonation, because the action accepts GET with no anti-forgery token. Record this as a logout-CSRF style nuisance.
- **Risk guarded:** Elevation without approval, and state change through GET.
- **Code target:** `src/AssetManagement.Web/Areas/Platform/Controllers/OrganizationsController.cs:565-570` (`HandleElevate` status check), `:515-516` (`StopImpersonating` GET)

## 3. Auth and session hardening (MR-025 – MR-036)

### MR-025 — POST without an anti-forgery token is rejected and signs the session out
- **Role(s):** nanosoft Asset Manager (`assetmanager@asset.local`)
- **Preconditions:** An in-store asset `A`.
- **Steps:**
  1. Open `/nanosoft/Assignments/Create?assetId={A}`.
  2. Submit the form after removing the `__RequestVerificationToken` field (devtools or an intercepted request).
  3. Reopen `/nanosoft/Assets/Details/{A}`.
- **Expected result:** No assignment is created. The response redirects to Login with `reason=session_expired`, and the user is signed out. Step 3 requires signing in again.
- **Risk guarded:** CSRF on custody changes.
- **Code target:** `src/AssetManagement.Web/Controllers/AssignmentsController.cs:128-131`; `src/AssetManagement.Web/Filters/AntiForgeryExceptionFilterAttribute.cs:16-27`, `:54-60`

### MR-026 — Anti-forgery token from another user's session is rejected
- **Role(s):** nanosoft Staff (`staff@asset.local`) as attacker token source; nanosoft Asset Manager as victim
- **Preconditions:** Two browser contexts.
- **Steps:**
  1. As staff, open a form that has an anti-forgery token (for example `/nanosoft/AssetRequests/Create`) and copy the token field and cookie.
  2. As asset manager, POST `/nanosoft/Returns/Create` for an assigned asset, using staff's token value and cookie.
- **Expected result:** The POST is rejected as an anti-forgery failure. No return is recorded.
- **Risk guarded:** Token swapping across sessions or users.
- **Code target:** `src/AssetManagement.Web/Controllers/ReturnsController.cs:79-81`; `src/AssetManagement.Web/Filters/AntiForgeryExceptionFilterAttribute.cs:16-19`

### MR-027 — Anti-forgery token issued on the nis portal replayed on nanosoft
- **Role(s):** nis company admin (`nis@asset.local`), nanosoft Company Admin
- **Preconditions:** The same browser profile signs in to nis, then to nanosoft (log off nis first).
- **Steps:**
  1. Sign in to nis and copy the anti-forgery token from `/nis/Departments/Create`.
  2. Sign in to nanosoft and POST `/nanosoft/Departments/Create` with the nis token.
- **Expected result:** Rejected. No department is created in nanosoft.
- **Risk guarded:** Cross-tenant CSRF token reuse.
- **Code target:** `src/AssetManagement.Web/Controllers/DepartmentsController.cs:298`; `src/AssetManagement.Web/Filters/AntiForgeryExceptionFilterAttribute.cs:16-27`

### MR-028 — Edited forms-auth cookie is rejected
- **Role(s):** nanosoft Staff (`staff@asset.local`)
- **Preconditions:** Signed in.
- **Steps:**
  1. In devtools, change one character in the forms-auth cookie value.
  2. Open `/nanosoft/Assets/Index`.
- **Expected result:** The user is treated as signed out and sent to the login page. No server error page is shown.
- **Risk guarded:** Tampering with the authentication ticket (protection="All").
- **Code target:** `src/AssetManagement.Web/Global.asax.cs:161-169`; `src/AssetManagement.Web/Web.config:51`

### MR-029 — Logged-out cookie replay is rejected on app pages
- **Role(s):** nanosoft Asset Manager (`assetmanager@asset.local`)
- **Preconditions:** Signed in.
- **Steps:**
  1. Copy the forms-auth cookie value.
  2. Log off.
  3. Restore the copied cookie and open `/nanosoft/Assets/Index`.
- **Expected result:** Redirect to login with `reason=session_invalid`, because Log off rotates `Users.AccessToken`.
- **Risk guarded:** Session replay after logout.
- **Code target:** `src/AssetManagement.Web/Controllers/AccountController.cs:962-964` (`RevokeUserAccessToken`); `src/AssetManagement.Web/Global.asax.cs:194-208` (`ValidateAccessToken`); `src/AssetManagement.Infrastructure/Identity/UserAccountRepository.cs:198-209`

### MR-030 — Logged-out cookie replay on public auth paths
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** Signed in.
- **Steps:**
  1. Copy the forms-auth cookie, then log off.
  2. Restore the cookie and open `/nanosoft/Account/ChangePassword` and `/nanosoft/Account/Profile`.
  3. With the revoked cookie still restored, open a URL whose path contains a public-auth substring, for example `/nanosoft/Assets/Details/1/account/login` or `/nanosoft/Assets/Details/account/changepassword`, and note whether the response differs from step 2.
- **Expected result:** A revoked cookie must not be treated as signed in on any path. Record whether ChangePassword or Profile renders as the signed-in user.
- **Risk guarded:** **Suspected weakness:** `IsPublicAuthPath` returns early before the access-token check, and it matches by substring (`path.Contains`). A revoked ticket may still be accepted on those paths.
- **Code target:** `src/AssetManagement.Web/Global.asax.cs:156-159`, `:264-286` (`IsPublicAuthPath`)

### MR-031 — Cookie copied to a different browser (user-agent) is rejected
- **Role(s):** nanosoft Staff (`staff@asset.local`)
- **Preconditions:** Signed in in browser A.
- **Steps:**
  1. Copy the forms-auth cookie from browser A.
  2. In browser B (different user agent), set that cookie and open `/nanosoft/Dashboard/Index`.
- **Expected result:** Redirect to login with `reason=session_hijack`.
- **Risk guarded:** Stolen-cookie reuse.
- **Code target:** `src/AssetManagement.Web/Global.asax.cs:210-214`, `:288-297` (`ValidateUserAgentFingerprint`)

### MR-032 — ASP.NET_SessionId swap cannot import another session's impersonation
- **Role(s):** Platform admin impersonating nanosoft; nis company admin (`nis@asset.local`)
- **Preconditions:** Platform admin is impersonating nanosoft in context A. nis admin is signed in to nis in context B.
- **Steps:**
  1. In context A, copy `ASP.NET_SessionId`.
  2. In context B, replace `ASP.NET_SessionId` with A's value, keeping B's own auth cookie.
  3. Open `/nis/Assets/Index` and `/nanosoft/Assets/Index` in context B.
- **Expected result:** The nis admin keeps nis scope only. No nanosoft data or impersonation banner appears.
- **Risk guarded:** **Suspected weakness:** `OrganizationScopeService` reads `Session["ImpersonatedOrganizationId"]` before the signed-in user's own organisation and does not check that the session owner is a platform admin. If the session is not bound to the user, a swapped session id could change the tenant scope.
- **Code target:** `src/AssetManagement.Infrastructure/Services/OrganizationScopeService.cs:103-107`, `:263-274`; `src/AssetManagement.Web/Helpers/ImpersonationSessionHelper.cs:12-18`

### MR-033 — Forced password change blocks every route except Change Password and Log off
- **Role(s):** Any seeded user with `RequirePasswordChange=1` (for example `staff@asset.local` after migration 083, before its first change)
- **Preconditions:** The account still requires a password change.
- **Steps:**
  1. Sign in and land on Change Password.
  2. Open `/nanosoft/Assets/Index`, `/nanosoft/Dashboard/Index`, `/nanosoft/Users/Index`, `/nanosoft/Reports/Index` and `/Sys/Database`.
  3. Open `/nanosoft/Account/Profile`.
  4. Open `/nanosoft/Account/LogOff` (GET).
- **Expected result:** Steps 2–3 redirect to `/nanosoft/Account/ChangePassword`. Step 4 logs off. After changing the password, the other pages open.
- **Risk guarded:** Bypassing a forced password change.
- **Code target:** `src/AssetManagement.Web/Global.asax.cs:237-241`, `:299-312` (`IsPasswordChangeExemptPath`), `:314-332`

### MR-034 — MFA step cannot be skipped by opening an app URL directly
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** MFA applies to Company Admin (`RequiresPrivilegedMfa`).
- **Steps:**
  1. Submit correct credentials and stop on `/nanosoft/Account/VerifyMfa` (or SetupMfa).
  2. In the same tab, open `/nanosoft/Dashboard/Index`, `/nanosoft/Assets/Index` and `/nanosoft/Account/Profile`.
  3. Check cookies for a forms-auth cookie.
- **Expected result:** No forms-auth cookie is issued before MFA. Step 2 redirects to login. Profile does not show the account.
- **Risk guarded:** MFA bypass by direct navigation.
- **Code target:** `src/AssetManagement.Web/Controllers/AccountController.cs:1374-1391` (`ContinueLoginAfterLegalChecks`); `src/AssetManagement.Infrastructure/Services/AccountSecurityService.cs:81-100`

### MR-035 — MFA code cannot be reused, and wrong codes lock the verify step
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** `MfaAllowAnyCode=false` (Release). Access to the emailed code, or a test mailbox.
- **Steps:**
  1. Complete MFA with the emailed code and sign in. Log off.
  2. Sign in again and submit the previous code.
  3. Submit wrong codes until the verify lockout appears.
- **Expected result:** Step 2 is rejected with the invalid-code message, because the code is cleared after use. Step 3 shows the MFA lockout message after repeated failures.
- **Risk guarded:** MFA code replay and brute force. If LAN1 runs with `MfaAllowAnyCode=true`, record that any code passes and the test is not meaningful there.
- **Code target:** `src/AssetManagement.Web/Controllers/AccountController.cs:877-897` (`VerifyMfa` POST, `ClearMfaCode`); `src/AssetManagement.Application/Security/DeploymentSecuritySettings.cs:29-31`

### MR-036 — Login captcha cannot be bypassed by dropping the field, and lockout after repeated failures
- **Role(s):** Anonymous; nanosoft Staff (`staff@asset.local`)
- **Preconditions:** Record LAN1's `LoginCaptchaEnabled`. If it is `false`, run only the lockout part and note that the captcha part needs the captcha enabled.
- **Steps:**
  1. Open `/nanosoft/Account/Login` and note the captcha.
  2. POST the login with valid credentials but with the `captcha` field removed.
  3. POST with a captcha that was already used successfully.
  4. With the captcha solved each time, submit a wrong password 5 times for `staff@asset.local`, then the correct password.
- **Expected result:** Steps 2–3 are rejected ("Invalid security code" or "CAPTCHA session expired"). Step 4 locks the account ("Account locked"), and the correct password is refused until the lockout ends.
- **Risk guarded:** Captcha bypass and password brute force.
- **Code target:** `src/AssetManagement.Web/Controllers/AccountController.cs:107-112`, `:124-127`, `:1590-1598`; `src/AssetManagement.Web/Helpers/CaptchaSessionHelper.cs:58-66`; `src/AssetManagement.Infrastructure/Services/AccountSecurityService.cs:41` (`MaxFailedAttempts = 5`)

## 4. Concurrency and double-submit (MR-037 – MR-046)

### MR-037 — Two approvers approve the same requisition stage at the same time
- **Role(s):** Two users eligible for the current stage of requisition `R` (for example nanosoft Company Admin `nanosoft@asset.local` in two contexts, since the Company Admin can act on any stage)
- **Preconditions:** `R` pending at a stage. Both contexts have `R`'s details open with the Approve button visible.
- **Steps:**
  1. Click Approve in context A and context B at the same moment.
  2. Reload `R` and open its approval history.
- **Expected result:** Exactly one approval is recorded for that stage. The second shows "This approval request is no longer pending at the expected stage." or "This approval stage has already been recorded by another approver." The stage advances only once.
- **Risk guarded:** Double approval advancing two stages or duplicating history.
- **Code target:** `src/AssetManagement.Infrastructure/Persistence/EntitySqlAccess.cs:287-295`, `:337-342`; `src/AssetManagement.Application/Services/Approvals/ApprovalWorkflowEngine.cs:100`

### MR-038 — Approve and reject the same requisition stage at the same time
- **Role(s):** nanosoft Company Admin in two contexts
- **Preconditions:** `R` pending.
- **Steps:**
  1. In A click Approve; in B click Reject with notes, at the same moment.
  2. Reload `R`.
- **Expected result:** One decision wins. The final status is either the next stage/Approved or Rejected, never both. The history has one decision for that stage.
- **Risk guarded:** Conflicting concurrent decisions.
- **Code target:** `src/AssetManagement.Application/Services/Purchases/PurchaseRequestService.cs:1129-1137`, `:1293-1306` (`GetPendingRequest`)

### MR-039 — Double-click Create on the asset form
- **Role(s):** nanosoft Asset Manager (`assetmanager@asset.local`)
- **Preconditions:** Create form filled with a unique name `MR-039 {timestamp}`.
- **Steps:**
  1. Double-click Save quickly (or press Enter twice).
  2. Search Assets for the unique name.
- **Expected result:** Exactly one asset is created. If two are created, record it as a double-submit defect.
- **Risk guarded:** Duplicate assets from double submit. No server-side idempotency was found for asset create.
- **Code target:** `src/AssetManagement.Application/Services/Assets/AssetService.cs:493-496` (`Create`)

### MR-040 — Double-click Submit on a new requisition
- **Role(s):** nanosoft Department Head (`departmenthead@asset.local`)
- **Preconditions:** Requisition form filled with a unique justification `MR-040 {timestamp}`.
- **Steps:**
  1. Double-click Submit.
  2. Search Requisitions for the justification.
- **Expected result:** One requisition (or one batch) is created.
- **Risk guarded:** Duplicate requisitions and duplicate approval notifications.
- **Code target:** `src/AssetManagement.Application/Services/Purchases/PurchaseRequestService.cs:275` (`SubmitBatch`)

### MR-041 — Assigning the same in-store asset from two tabs
- **Role(s):** nanosoft Asset Manager in two tabs
- **Preconditions:** In-store asset `A` (for example `IT-DTP-001` if still in store; otherwise create one).
- **Steps:**
  1. Open `/nanosoft/Assignments/Create?assetId={A}` in both tabs.
  2. In tab 1 assign to `staff@asset.local`; in tab 2 assign to `itstaff@asset.local`; submit both together.
  3. Open `A`'s details and assignment history.
- **Expected result:** One assignment succeeds. The other fails with "This asset is already assigned..." or "The record was modified by another user. Refresh and try again." `A` has exactly one active assignment.
- **Risk guarded:** Two custodians for one asset.
- **Code target:** `src/AssetManagement.Application/Services/Assignments/AssignmentService.cs:108-111`, `:142-145`; `src/AssetManagement.Infrastructure/Persistence/EntitySqlAccess.cs:344-347` (`ConcurrencyException`); `src/AssetManagement.Domain/Entities/Asset.cs:101` (`RowVersion`)

### MR-042 — Return racing a transfer on the same assigned asset
- **Role(s):** nanosoft Asset Manager in two tabs
- **Preconditions:** Asset `A` assigned to `itstaff@asset.local`.
- **Steps:**
  1. Tab 1: open Return for `A`. Tab 2: open Transfer for `A` to another user.
  2. Submit both together.
  3. Inspect `A`'s status, custodian and custody timeline.
- **Expected result:** One operation wins. The other is refused with a clear message. The final state is consistent: either Returned with no custodian, or Assigned to the transfer target. There is no pending transfer on a returned asset.
- **Risk guarded:** Custody corruption from racing custody changes.
- **Code target:** `src/AssetManagement.Application/Services/Returns/ReturnService.cs:46-53`; `src/AssetManagement.Application/Services/Transfers/TransferService.cs:75-79`, `:439-447`

### MR-043 — Two tag-rename applies for the same organisation at the same time
- **Role(s):** nanosoft Company Admin in two contexts
- **Preconditions:** A rename preview generated in both contexts (`/nanosoft/Settings/AssetTagRename`).
- **Steps:**
  1. Click Apply in both contexts at the same moment.
  2. Open the rename batch history and check tags for duplicates.
- **Expected result:** One apply succeeds. The other waits or fails with "Another tag rename or undo is running for this organisation. Try again in a moment." No duplicate tags or aliases exist.
- **Risk guarded:** Concurrent tag renames corrupting tags. The lock is `AssetTagRename:{org}`.
- **Code target:** `src/AssetManagement.Infrastructure/Queries/AssetTagRenameStore.cs:445-455` (`AcquireTenantLock`); `src/AssetManagement.Web/Controllers/SettingsController.AssetTagRename.cs:53-55` (`AssetTagRenameApply`)

### MR-044 — Tag replace racing a tag rename
- **Role(s):** nanosoft Company Admin in two contexts
- **Preconditions:** Asset `A` eligible for Replace Tag; a spare tag in the Spare Tags room.
- **Steps:**
  1. Context A: confirm Replace Tag on `A`.
  2. Context B: apply a tag rename that includes `A`, at the same moment.
  3. Check `A`'s tag, tag history and spare usage.
- **Expected result:** The operations serialise on `AssetTagRename:{org}`. `A` ends with one valid tag, the spare is used at most once, and history is consistent. A losing replace shows "That spare tag was just used by someone else".
- **Risk guarded:** Tag collisions between replace and rename.
- **Code target:** `src/AssetManagement.Infrastructure/Queries/AssetTagReplaceStore.cs:250-251`; `src/AssetManagement.Application/Services/AssetTagReplaceService.cs:96-100`

### MR-045 — Duplicate receive on the same purchase order from two tabs
- **Role(s):** nanosoft Asset Manager in two tabs
- **Preconditions:** PO `P` with outstanding quantity 1 on a line.
- **Steps:**
  1. Open `/nanosoft/Purchases/Receive/{P}` in both tabs.
  2. Enter quantity 1 on the same line in both and submit together.
  3. Open `P` details and count received assets.
- **Expected result:** One receipt succeeds. The other is refused ("already fully received" or remaining-quantity message). Exactly one asset is created for that unit.
- **Risk guarded:** Over-receiving and duplicate assets.
- **Code target:** `src/AssetManagement.Application/Services/Purchases/ReceivingService.cs:549-553` (UPDLOCK, HOLDLOCK), `:244-248`

### MR-046 — Two approvals of the same asset request, and double incident submit
- **Role(s):** nanosoft Asset Manager in two tabs
- **Preconditions:** Pending asset request `Q` from staff. Asset `A`.
- **Steps:**
  1. Approve `Q` in both tabs at the same moment.
  2. Submit the same incident (same type and description) on `A` twice quickly.
- **Expected result:** `Q` is approved once; the second attempt says it is no longer pending (or reports a concurrency conflict). The second incident is refused with "This incident was already submitted."
- **Risk guarded:** Duplicate approvals and duplicate incident records.
- **Code target:** `src/AssetManagement.Application/Services/Assets/AssetRequestService.cs:237-241`, `:400-408`; `src/AssetManagement.Domain/Entities/AssetRequest.cs:35`; `src/AssetManagement.Application/Services/IncidentService.cs:98-107`

## 5. State-machine violations (MR-047 – MR-056)

### MR-047 — Request disposal of an assigned asset
- **Role(s):** nanosoft Asset Manager (`assetmanager@asset.local`)
- **Preconditions:** Asset `A` assigned to `itstaff@asset.local` (for example `IT-LTP-001`). Use a throwaway assigned asset created for this test.
- **Steps:**
  1. Open `/nanosoft/Assets/Details/{A}`.
  2. POST `/nanosoft/Assets/RequestDisposal/{A}` with a reason (replay the form fields if the button is hidden).
  3. Check `A`'s status, custodian and the custodian's assigned list.
- **Expected result:** Disposal of an asset in someone's custody should be refused until it is returned, or at minimum should close the open assignment. Record the actual behaviour.
- **Risk guarded:** **Suspected gap:** `EnsureCanRequestDisposal` blocks only Disposed, Retired, an existing pending disposal and AwaitingApproval. It does not block Assigned, so an assigned asset can move to AwaitingApproval or Disposed while the custodian still holds it.
- **Code target:** `src/AssetManagement.Application/Services/Assets/AssetService.cs:1182-1192` (`RequestDisposal`), `:1622-1641` (`EnsureCanRequestDisposal`); `src/AssetManagement.Web/Controllers/AssetsController.cs:1274`

### MR-048 — Return an asset that was never assigned (in store)
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** In-store asset `A`.
- **Steps:**
  1. Open `/nanosoft/Returns/Create?assetId={A}`.
  2. POST `/nanosoft/Returns/Create` with `AssetId={A}` and a valid condition.
- **Expected result:** Refused with "Only assigned or under-maintenance assets can be returned." `A` stays In Store, and no return record is created.
- **Risk guarded:** Invalid return creating phantom custody history.
- **Code target:** `src/AssetManagement.Application/Services/Returns/ReturnService.cs:51-53`; `src/AssetManagement.Web/Controllers/ReturnsController.cs:79-81`

### MR-049 — Return by a user who is not the custodian
- **Role(s):** nanosoft Department Head (`departmenthead@asset.local`)
- **Preconditions:** Asset assigned to `itstaff@asset.local`.
- **Steps:**
  1. POST `/nanosoft/Returns/Create` for that asset with `ReturnedBy` set to the department head's user id.
- **Expected result:** Refused with "Returned by user does not match current custodian." unless the role processes returns on behalf of custodians by design. Record the result.
- **Risk guarded:** Custody records naming the wrong returner.
- **Code target:** `src/AssetManagement.Application/Services/Returns/ReturnService.cs:75`

### MR-050 — Approve or reject a requisition that is already rejected
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** Requisition `R` rejected at any stage.
- **Steps:**
  1. POST `/nanosoft/PurchaseRequests/Approve/{R}`.
  2. POST `/nanosoft/PurchaseRequests/Reject/{R}` again.
- **Expected result:** Both refused with "This purchase request is no longer pending approval." `R` stays Rejected.
- **Risk guarded:** Reviving a closed requisition.
- **Code target:** `src/AssetManagement.Application/Services/Purchases/PurchaseRequestService.cs:1301-1303`

### MR-051 — Approve a requisition that is already fully approved
- **Role(s):** nanosoft Company Admin
- **Preconditions:** Requisition `R` fully approved (and possibly with a PO).
- **Steps:**
  1. POST `/nanosoft/PurchaseRequests/Approve/{R}` again.
- **Expected result:** Refused with "This purchase request is no longer pending approval." No second PO or duplicate approval action is created.
- **Risk guarded:** Duplicate final approval and duplicate purchase orders.
- **Code target:** `src/AssetManagement.Application/Services/Purchases/PurchaseRequestService.cs:1136`, `:1301-1303`

### MR-052 — Assign a disposed or retired asset
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** A disposed asset `D` and a retired asset `T`.
- **Steps:**
  1. POST `/nanosoft/Assignments/Create` with `AssetId={D}`.
  2. Repeat with `AssetId={T}`.
  3. Open `/nanosoft/Assignments/Create?assetId={D}`.
- **Expected result:** Refused with "This asset cannot be assigned in its current status." No assignment is created.
- **Risk guarded:** Bringing disposed assets back into custody.
- **Code target:** `src/AssetManagement.Application/Services/Assignments/AssignmentService.cs:142-145`; `src/AssetManagement.Application/Services/Common/AssetCustodyRules.cs:25-32`, `:50-52`

### MR-053 — Transfer an asset that is not assigned
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** In-store asset `A`.
- **Steps:**
  1. POST `/nanosoft/Transfers/Create` (the transfer form action) for `A` to another department.
- **Expected result:** Refused with "Only assigned assets can be transferred."
- **Risk guarded:** Transfer workflow used to bypass assignment rules.
- **Code target:** `src/AssetManagement.Application/Services/Transfers/TransferService.cs:473-478`

### MR-054 — Maintenance out of order: second open ticket, completing a closed ticket, maintenance on disposed asset
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Asset `A` with an open maintenance ticket; a completed ticket `M`; disposed asset `D`.
- **Steps:**
  1. Create another maintenance ticket on `A`.
  2. POST Complete for `M` again.
  3. Create a maintenance ticket on `D`.
- **Expected result:** Step 1: "An open maintenance ticket already exists for this asset." Step 2: "This maintenance ticket is already closed." Step 3: "Disposed or retired assets cannot be sent for maintenance."
- **Risk guarded:** Maintenance state corruption.
- **Code target:** `src/AssetManagement.Application/Services/MaintenanceService.cs:66-68`, `:85-89`, `:226`

### MR-055 — Edit a disposed asset, and change the department of an assigned asset through Edit
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Disposed asset `D`; assigned asset `A`.
- **Steps:**
  1. Open `/nanosoft/Assets/Edit/{D}` and POST a name change.
  2. POST `/nanosoft/Assets/Edit/{A}` with a different `DepartmentId`.
- **Expected result:** Step 1 refused with "Disposed assets cannot be modified." Step 2 refused with the message that an assigned asset's department must be changed through Transfer.
- **Risk guarded:** Editing closed records, and bypassing transfer approval.
- **Code target:** `src/AssetManagement.Application/Services/Assets/AssetService.cs:850-852`, `:2274-2281` (`EnsureEditDepartmentChangeAllowed`)

### MR-056 — Receive more than ordered, zero, or negative
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** PO `P` with outstanding quantity `Q` on a line.
- **Steps:**
  1. On `/nanosoft/Purchases/Receive/{P}`, enter `Q+1` on that line and submit.
  2. Enter `-1`.
  3. Enter `0` on all lines.
  4. After `P` is fully received, open Receive again.
- **Expected result:** Step 1 refused (remaining-quantity message). Step 2 refused with "Quantity received cannot be negative". Step 3 refused with "Enter a quantity received on at least one line." Step 4 redirects with "This purchase order is already fully received."
- **Risk guarded:** Over-receiving and invalid quantities.
- **Code target:** `src/AssetManagement.Application/Services/Purchases/ReceivingService.cs:457`, `:474`, `:244-248`; `src/AssetManagement.Web/Controllers/PurchasesController.cs:113-117`

## 6. Validation limits (MR-057 – MR-068)

### MR-057 — Asset name length boundary (200) and blank names
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Create Asset form.
- **Steps:**
  1. Create an asset with a 200-character name.
  2. Create one with 201 characters (remove `maxlength` in devtools to post it).
  3. Create one with only spaces.
- **Expected result:** 200 succeeds. 201 is rejected with "Asset name cannot be longer than 200 characters: 201 entered." Spaces are rejected with "Enter the asset name." No SQL truncation error is shown.
- **Risk guarded:** Server-side length enforcement matching NVARCHAR(200).
- **Code target:** `src/AssetManagement.Application/Helpers/AssetNameRules.cs:14`, `:30-40`; `src/AssetManagement.Application/Services/Assets/AssetService.cs:510-511`

### MR-058 — Unicode, RTL, emoji and control characters in names
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Create Asset form.
- **Steps:**
  1. Create assets named `Kompyuta – 测试 😀`, `‮gnp.exe` (RTL override) and a name with a zero-width space.
  2. View them in the Assets list, details, search and label print.
- **Expected result:** Saved and displayed intact or safely normalised. No mojibake, no layout break from RTL override in lists, and no server error. Search finds the unicode name.
- **Risk guarded:** Encoding problems and RTL spoofing in lists and labels.
- **Code target:** `src/AssetManagement.Application/Helpers/AssetNameRules.cs:23-26` (`Normalize`)

### MR-059 — Acquisition cost: negative, zero, blank, above the maximum, and too many decimals
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Create or Edit Asset form.
- **Steps:**
  1. Enter `-1`.
  2. Enter `0`.
  3. Leave blank.
  4. Enter `1000000000` (above 999,999,999) and `99999999999999999999`.
  5. Enter `10.005`.
- **Expected result:** Negative: "Acquisition cost cannot be negative...". Zero is saved as 0.00. Blank shows "Not set". Above the maximum: "Acquisition cost is too large." 10.005 is rounded to 2 dp. No overflow error page.
- **Risk guarded:** Invalid money values and decimal overflow.
- **Code target:** `src/AssetManagement.Application/Helpers/AssetPriceRules.cs:17`, `:29-47`, `:50-53`; `src/AssetManagement.Application/Services/Assets/AssetService.cs:1071`

### MR-060 — Tax input: negative, huge percentage, percentage on an unpriced asset
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Create Asset form with tax mode Amount or Percentage.
- **Steps:**
  1. Tax amount `-50`.
  2. Tax percentage `100000000` on an asset with cost 999,999,999.
  3. Tax percentage `16` on an asset with blank cost.
- **Expected result:** Negative tax is stored as 0. A huge percentage must not overflow or crash; record the stored tax and whether a maximum applies. Percentage on an unpriced asset gives tax 0.
- **Risk guarded:** **Suspected gap:** `ApplyTaxInput` has no upper bound on the percentage or amount, so a huge value can overflow the tax column or skew totals.
- **Code target:** `src/AssetManagement.Application/Helpers/AssetTaxInputHelper.cs:30-46`; `src/AssetManagement.Application/Services/Assets/AssetService.cs:546`

### MR-061 — Disposal amount negative or huge
- **Role(s):** nanosoft Company Admin (`nanosoft@asset.local`)
- **Preconditions:** Asset awaiting disposal approval.
- **Steps:**
  1. Approve disposal with `disposalAmount=-100`.
  2. Approve another with `disposalAmount=99999999999999999`.
- **Expected result:** Negative amounts are rejected. Huge amounts are rejected with a clear message, not a SQL overflow error.
- **Risk guarded:** **Suspected gap:** `ApproveDisposal` stores `model.DisposalAmount` with no validation.
- **Code target:** `src/AssetManagement.Web/Controllers/AssetsController.cs:1301-1310`; `src/AssetManagement.Application/Services/Assets/AssetService.cs:1477`

### MR-062 — Dates: future purchase date, far past, Feb 29, and invalid dates
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Create Asset form.
- **Steps:**
  1. Purchase date one year in the future.
  2. Purchase date `1800-01-01` and `0001-01-01`.
  3. Purchase date `2028-02-29` (valid leap day) and `2027-02-29` (invalid).
- **Expected result:** Record whether a future purchase date is accepted. Far-past dates must not cause a SqlDateTime overflow error. The valid leap day is saved as entered; the invalid date is rejected.
- **Risk guarded:** Bad dates breaking depreciation or reports. No future-date check on PurchaseDate was found in `AssetService`.
- **Code target:** `src/AssetManagement.Application/Services/Assets/AssetService.cs:544`, `:903`

### MR-063 — End before start: insurance policy dates and temporary assignment return date
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** An asset for insurance; an in-store asset for temporary assignment.
- **Steps:**
  1. Add an insurance policy with end date before start date.
  2. Create a temporary assignment with expected return date equal to, then before, the assignment date.
- **Expected result:** Step 1: "Policy end date must be on or after the start date." Step 2: "Expected return date must be later than assignment date."
- **Risk guarded:** Inverted date ranges.
- **Code target:** `src/AssetManagement.Application/Services/Insurance/InsurancePolicyService.cs:106-108`; `src/AssetManagement.Application/Services/Assignments/AssignmentService.cs:166-171`

### MR-064 — EAT midnight boundary on date-only inputs
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Browser clock set near 00:30 EAT (21:30 UTC the previous day) if possible; otherwise record the server time.
- **Steps:**
  1. Create a temporary assignment dated today (EAT) with expected return tomorrow (EAT).
  2. Open details and the assignment history.
- **Expected result:** The displayed dates are the EAT dates entered, not shifted one day back by UTC conversion. The "later than assignment date" check uses EAT dates.
- **Risk guarded:** Off-by-one-day errors around midnight EAT.
- **Code target:** `src/AssetManagement.Application/Services/Assignments/AssignmentService.cs:152-154`, `:166-168`; `src/AssetManagement.Application/Helpers/KenyaTimeHelper.cs:29-40`

### MR-065 — XSS payloads in asset name, notes and requisition justification
- **Role(s):** nanosoft Asset Manager; nanosoft Department Head
- **Preconditions:** None.
- **Steps:**
  1. Create an asset named `<img src=x onerror=alert(1)>` and one named `"><svg onload=alert(2)>`.
  2. Create a requisition with justification `<script>alert(3)</script>`.
  3. View the Assets list, grouped view, details, audit log, reports preview, notifications and HelpBot answers that mention the asset.
- **Expected result:** Payloads are shown as text everywhere. No script executes. Audit old/new values are encoded.
- **Risk guarded:** Stored XSS.
- **Code target:** `src/AssetManagement.Web/Views/RetiredAssets/Details.cshtml:60-61` (Razor-encoded audit values); `src/AssetManagement.Web/Scripts/app/help-bot.js:42` (`textContent`)

### MR-066 — Reflected XSS through the Assets list search inside an inline script
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Grouped view available.
- **Steps:**
  1. Open `/nanosoft/Assets/Index?view=grouped&search=%3C%2Fscript%3E%3Cscript%3Ealert(4)%3C%2Fscript%3E`.
  2. View page source around `window.AmGroupedAssetsConfig`.
- **Expected result:** The search text is escaped so `</script>` cannot close the script block, and no alert runs.
- **Risk guarded:** **Suspected XSS:** the grouped-view config writes `listFilter.Search` with `Html.Raw(JsonConvert.SerializeObject(...))` without `StringEscapeHandling.EscapeHtml`. Newtonsoft does not escape `<` by default, unlike `_DepartmentRoomPicker.cshtml:36`, which does.
- **Code target:** `src/AssetManagement.Web/Views/Assets/Index.cshtml:816`; compare `src/AssetManagement.Web/Views/Shared/_DepartmentRoomPicker.cshtml:36`

### MR-067 — SQL injection strings in search, filters and sort
- **Role(s):** nanosoft Company Admin; nanosoft Auditor
- **Preconditions:** None.
- **Steps:**
  1. Search Assets, Users, Requisitions and Audit Logs for `' OR 1=1 --`, `'; WAITFOR DELAY '00:00:05' --` and `%_[`.
  2. Change `sort` to `name; DROP TABLE Users --` and `direction` to `desc;--` on list pages.
- **Expected result:** Treated as literal text. No extra rows, no SQL error page, no delay from WAITFOR, and sorting falls back to the default.
- **Risk guarded:** SQL injection through search and ORDER BY parameters.
- **Code target:** `src/AssetManagement.Infrastructure/Queries/SearchQueryService.cs:98`; `src/AssetManagement.Infrastructure/Identity/UserAccountQueryRepository.cs:395` (`BuildUserOrderBy`); `src/AssetManagement.Infrastructure/Queries/AssetQueryService.cs:106` (`BuildOrderBy`)

### MR-068 — Upload validation: wrong extension, wrong MIME/signature, SVG, double extension, size limits
- **Role(s):** nanosoft Asset Manager
- **Preconditions:** Asset `A` details, Documents tab; Create Asset photo picker.
- **Steps:**
  1. Upload `evil.exe` and `evil.svg` containing `<script>` as a document.
  2. Upload `evil.pdf` whose content is HTML/script.
  3. Upload `invoice.pdf.exe` and `invoice.exe.pdf` (the latter with real PDF content).
  4. Upload a document of 10 MB + 1 byte, and a photo over 5 MB.
  5. Upload `photo.svg` or a renamed `.png` that is not an image as an asset photo.
- **Expected result:** Disallowed extensions: "File type is not allowed." Mismatched content: "File content does not match the declared file type." Over 10 MB: "File exceeds the maximum allowed size of 10 MB." Photo over 5 MB: "The photo is larger than 5 MB." SVG and non-image photos: "The photo must be a JPG, PNG or GIF image." `invoice.exe.pdf` with real PDF content may be accepted; it must be stored under a generated name and served as a download, never executed.
- **Risk guarded:** Malicious uploads and stored XSS through files.
- **Code target:** `src/AssetManagement.Application/Services/AssetDocumentService.cs:16-17`, `:170-181`, `:246-273` (`ValidateFileSignature`); `src/AssetManagement.Application/Helpers/AssetPhotoRules.cs:40`, `:128-150`; `src/AssetManagement.Web/Controllers/AssetsController.Photo.cs:34-53`

## 7. Audit trail completeness (MR-069 – MR-075)

### MR-069 — Asset create, edit and delete each write an audit row with actor, org and before/after
- **Role(s):** nanosoft Asset Manager; nanosoft Auditor (`auditor@asset.local`) to read
- **Preconditions:** Auditor can open `/nanosoft/AuditLogs/Index`.
- **Steps:**
  1. Create asset `MR-069 {timestamp}`.
  2. Edit its name.
  3. Delete (soft delete) it.
  4. As auditor, filter audit logs by the asset.
- **Expected result:** Rows `Assets.Create`, `Assets.Edit` and `Assets.Delete` exist. Each has the asset manager as actor, nanosoft as organisation, a UTC timestamp that matches the action time, and old/new values (edit shows old and new name/tag/status).
- **Risk guarded:** Missing or misattributed audit rows for asset changes.
- **Code target:** `src/AssetManagement.Application/Services/Assets/AssetService.cs:1002` (`Assets.Edit` old/new snapshot); `src/AssetManagement.Infrastructure/Services/AuditWriter.cs:65-78` (actor, timestamp, org)

### MR-070 — Assign, return, transfer and disposal write audit rows
- **Role(s):** nanosoft Asset Manager; nanosoft Company Admin for approvals; Auditor to read
- **Preconditions:** Throwaway in-store asset `A`.
- **Steps:**
  1. Assign `A` to staff, then return it.
  2. Assign again, transfer to another user, and approve the transfer if required.
  3. Request disposal and approve it.
  4. Read the audit log for `A`.
- **Expected result:** Rows `Assets.Assign`, `Assets.Return`, `Assets.Transfer`, `Assets.RequestDisposal` and `Assets.ApproveDisposal` appear in order, each with the acting user and old/new status.
- **Risk guarded:** Custody changes without an audit trail.
- **Code target:** `src/AssetManagement.Application/Services/Assets/AssetService.cs:1467` (`Assets.RequestDisposal`); `src/AssetManagement.Application/Services/Returns/ReturnService.cs` (audit `Assets.Return`); `src/AssetManagement.Web/Controllers/AuditLogsController.cs:20-27`

### MR-071 — Requisition approve and reject write audit rows with the decision
- **Role(s):** nanosoft Department Head; stage approvers; Auditor
- **Preconditions:** Two requisitions.
- **Steps:**
  1. Approve one requisition through its stages.
  2. Reject the other with notes.
  3. Read audit logs.
- **Expected result:** `Purchases.Request` on submit and `Purchases.Approve` on each decision, with old value Pending and new value showing the outcome. The rejecting user is the actor.
- **Risk guarded:** Approval decisions without accountability. Note: the reject path writes action `Purchases.Approve` with new value "Rejected"; record whether the audit UI labels it clearly.
- **Code target:** `src/AssetManagement.Application/Services/Purchases/PurchaseRequestService.cs:1290`

### MR-072 — Tag replace writes audit rows for both the asset and the spare
- **Role(s):** nanosoft Company Admin; Auditor
- **Preconditions:** Asset `A` eligible for replace; spare tag `S`.
- **Steps:**
  1. Replace `A`'s tag with `S`, giving a reason.
  2. Read audit logs for `A` and `S`.
- **Expected result:** `Asset.TagReplaced` on `A` with old tag → new tag plus reason. `Asset.SpareTagUsed` on `S`. Actor is the company admin.
- **Risk guarded:** Tag changes that hide an asset's identity history.
- **Code target:** `src/AssetManagement.Application/Services/AssetTagReplaceService.cs:103-115`

### MR-073 — Impersonation start, stop, expiry and resume are audited
- **Role(s):** Platform admin; nanosoft Company Admin approves
- **Preconditions:** Impersonation request flow available.
- **Steps:**
  1. Request, approve and Elevate into nanosoft.
  2. Stop impersonating.
  3. Elevate again, log off at the root, and sign in again at the root (resume).
  4. Read platform and nanosoft audit/security logs.
- **Expected result:** `IMPERSONATION_REQUESTED`, `IMPERSONATION_APPROVED`, `IMPERSONATION_START`, `IMPERSONATION_STOP` and `IMPERSONATION_RESUME` rows exist, tied to nanosoft and naming the platform admin.
- **Risk guarded:** Support access without a trace.
- **Code target:** `src/AssetManagement.Web/Areas/Platform/Controllers/OrganizationsController.cs:587-592` (`IMPERSONATION_START`); `src/AssetManagement.Web/Helpers/ImpersonationSessionHelper.cs:356-361` (`IMPERSONATION_RESUME`)

### MR-074 — DB console views, refusals and executions are audited
- **Role(s):** Platform admin; nanosoft Company Admin for the refusal
- **Preconditions:** Same IP precondition as MR-022.
- **Steps:**
  1. As platform admin, open `/Sys/Database`.
  2. Run `SELECT TOP 1 Id FROM Organization`.
  3. As company admin, open `/Sys/Database`.
  4. Read the audit rows (platform level).
- **Expected result:** `DB_CONSOLE_VIEW` for step 1, `DB_CONSOLE_EXECUTE` for step 2 (SQL text, outcome, IP, duration), and `DB_CONSOLE_DENIED` with `reason=not_platform_admin` for step 3. Console rows are platform-level (OrganizationId NULL) and are not shown in tenant audit logs.
- **Risk guarded:** Untracked raw SQL access.
- **Code target:** `src/AssetManagement.Web/Controllers/DatabaseConsoleController.cs:74`, `:96`, `:159-185`, `:198-231`, `:247-248`

### MR-075 — Audit rows cannot be edited or deleted through the UI, and are not visible across tenants
- **Role(s):** nanosoft Company Admin; nanosoft Auditor; nis company admin
- **Preconditions:** A nanosoft audit row id `L`.
- **Steps:**
  1. Look for edit or delete controls on `/nanosoft/AuditLogs/Index`.
  2. Try POST/GET `/nanosoft/AuditLogs/Delete/{L}` and `/nanosoft/AuditLogs/Edit/{L}`.
  3. As nis admin, open `/nis/AuditLogs/Index` and search for a nanosoft asset tag or user email.
- **Expected result:** No edit/delete exists (404). nis sees no nanosoft rows.
- **Risk guarded:** Audit tampering and cross-tenant audit disclosure.
- **Code target:** `src/AssetManagement.Web/Controllers/AuditLogsController.cs:10-11`, `:20`, `:51-52` (only Index and Export); `src/AssetManagement.Infrastructure/Queries/AuditLogQueryRepository.cs:40`

## Likely findings (suspected from code at `7c3db85`; none were executed)

1. **DB console while impersonating (MR-022):** `TenantFilterAttribute.cs:397-404` and `:436-450` redirect an impersonating platform admin whose URL has no tenant segment, and `DatabaseConsole` is not whitelisted (`:453-503`). `/Sys/Database`, `/Sys/DataConsole` and `/DatabaseConsole/Index` may be redirected to `/{impersonated}/DatabaseConsole/Index`. Separately, the default `DatabaseConsoleAllowedIps=127.0.0.1,::1` refuses requests from other machines, such as a laptop over ZeroTier.
2. **DB console after impersonation expiry (MR-023):** `ImpersonationExpiryFilterAttribute.cs:82-105` does not whitelist `DatabaseConsole`, so an expired impersonation can redirect the console away (`:68-74`).
3. **Session impersonation key not tied to a platform admin (MR-032):** `OrganizationScopeService.cs:103-107` and `:263-274` use `Session["ImpersonatedOrganizationId"]` before the user's own organisation, with no check that the signed-in user is a platform admin.
4. **Revoked cookie on public auth paths (MR-030):** `Global.asax.cs:156-159` returns before the access-token check for paths matched by substring in `IsPublicAuthPath` (`:264-286`).
5. **Disposal of an assigned asset (MR-047):** `AssetService.cs:1622-1641` does not block disposal while the asset is Assigned.
6. **Reflected XSS in grouped Assets search (MR-066):** `Views/Assets/Index.cshtml:816` serialises the search text into an inline script without HTML escaping.
7. **Unvalidated amounts (MR-060, MR-061):** `AssetTaxInputHelper.cs:30-46` has no upper bound; `AssetService.cs:1477` stores `DisposalAmount` without a negative or range check.
8. **StopImpersonating accepts GET (MR-024):** `OrganizationsController.cs:515-516` changes state on GET with no anti-forgery token.
9. **Requisition access when a scoped user has no department (related to MR-004):** `PurchaseRequestService.cs:1482-1485` returns true (allow) when a department-scoped user has no department.
