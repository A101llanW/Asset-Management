# Frontend UI reference

## Shared partials (`Views/Shared/`)

| Partial | View model / notes |
|---------|-------------------|
| `_PageHeader` | `PageHeaderViewModel` — title, subtitle, breadcrumbs, back link, up to 3 header actions (URL or modal target) |
| `_Pagination` | `PaginationViewModel` — preserves query string, shows when `TotalPages > 1` |
| `_FormActions` | `FormActionsViewModel` — submit + optional back link |
| `_Alerts` | TempData success/error (included in layouts) |
| `_SidebarNav` | Main nav (layout) |
| `_ListBulkToolbar` | Bulk list operations |
| `_ApprovalActions`, `_ApprovalHistory`, `_ApprovalProcessMatrix` | Approval UI |
| `_AssetWorkflowContext` | Asset context banner on workflow forms |
| `_WorkflowFormScripts` | Shared workflow JS |
| `_AssetClassificationPickerModal`, `_AssetSubTypePickerModal` | Shared asset pickers |
| `_DepartmentRoomPicker` | `DepartmentRoomPickerVm` — linked department + room type-ahead (`dept-room-picker.js`); text inputs are unnamed; page posts via hidden fields |
| `_AttachmentUpload`, asset `_*Tab` partials | Asset detail tabs and uploads |

**Supplier-specific** (`Views/Suppliers/`):

| Partial | Notes |
|---------|--------|
| `_CatalogAssetPickerModal` | Catalog asset picker modal; included from `Create.cshtml` / `Details.cshtml` |

Platform area: `Areas/Platform/Views/Shared/_PlatformNav.cshtml`, `_PlatformUserList`, etc.

## View models (`AssetManagement.Web.ViewModels`)

- `PageHeaderViewModel`, `FormActionsViewModel`, `PaginationViewModel`
- `ListPageViewModel<T>` for paginated lists
- `DepartmentRoomPickerVm` — `IdPrefix`, `Options`, selected department/room IDs and display names, layout flags (`Small`, `ColumnClass`, `ShowLabels`)
- Breadcrumb items: label + optional URL (empty URL = current page)

## Helpers

- `Html.HasPermission("Resource.Action")` — show/hide buttons and links
- `Html.SortLink(...)` — sortable column headers on list pages
- `StatusHtmlHelpers.ToBadgeClass` — map bool/status to Bootstrap badge classes
- `LiveFilterRequest` — `IsLiveFilter`, `ResolveLayout`; header `X-Live-Filter: 1`

## Auth theme (login / auth portal)

- `Views/Shared/_Layout.cshtml`: when `ViewBag.ShowLoginBackground == true`, loads `auth-portal.css`, sets `body.am-login-page` with `am-auth-theme-light` or `am-auth-theme-dark`, and reads `localStorage` key `amAuthTheme` (inline script + `data-am-auth-theme` on `<html>`)
- `Scripts/app/auth-theme.js` — toggle control on auth pages; toggles body classes `am-auth-theme-light` / `am-auth-theme-dark`
- Dark styles live in `Content/css/auth-portal.css` and related rules in `am-animations.css` (e.g. `body.am-auth-theme-dark …`)

## Live as-you-type list filter

- `_ViewStart.cshtml` calls `LiveFilterRequest.ResolveLayout` to use `~/Views/Shared/_LiveFilterLayout.cshtml` for live AJAX requests (chrome-free body; scripts/modals sections discarded per request)
- Client: `Scripts/app/live-filter.js` — debounced GET on forms matching `form[data-live-filter-form]`; sends `X-Live-Filter: 1`; swaps HTML inside `data-live-results` selector (default finds nearest `[data-live-results]` from form parent)
- Form attributes: `data-live-filter-form`, required `data-live-results="#containerId"`; optional `data-live-filter-debounce` (ms)
- Examples: `Views/Suppliers/Index.cshtml`, `Views/Assets/Index.cshtml`, `Views/Users/Index.cshtml`

## List/filter JS hooks

- **Server live filter** — `data-live-filter-form` / `data-live-results` (see above)
- **Client-only table filter** — `data-am-table-filter` on search inputs with `am-filterable-table` / `data-am-filterable` on tables (where used)

## Department + room picker

- Partial: `Views/Shared/_DepartmentRoomPicker.cshtml`
- Script: `Scripts/app/dept-room-picker.js` (wired via `data-am-deptroom` on wrapper)
- Options model: `DepartmentRoomOptionsVm` (Application layer) passed on `DepartmentRoomPickerVm.Options`
- Used on asset list filters, bulk print panel, and similar scoped lists