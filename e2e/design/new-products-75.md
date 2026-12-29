# Nanosoft Asset Management: 75 new UI test specs (NP-001 to NP-075)

- Author: New Products (share of the 150 tests requested by Allan through Jensen · Engineering Lead).
- Written: Tue 29 Dec 2026, EAT (UTC+3).
- Target: LAN1 at `http://10.47.80.172:8080/`, tenants `nanosoft` (`/nanosoft/...`) and `nis` (`/nis/...`).
- Status: written specs only. No test was run against LAN1 or any other site.
- Source read: `/workspace/jel17-lan1/repo` (commit 7c3db85, 28 Dec 2026), which holds the 37 files and 153 tests under `e2e/tests`. Screen names, buttons, statuses and messages below come from that source.

## Rules for every test

1. Use only LAN1. Never open the live site nanosoft.africa.
2. Never send anything to the Zebra ZD421 printer. On a label page, look at the preview only. Do not click **Print to Zebra** or **Print label**.
3. Mark all test data with the prefix `TMP-` (asset names, serials, item names, justifications, notes, policy numbers). Put the test ID in the data, for example `TMP-NP-023 laptop`.
4. Passwords: use the seeded password from the vault. No password is written in this file.
5. Use a separate browser context (or a private window) for each role, so that two roles can be signed in at the same time.
6. Cleanup: at the end of each test, archive each `TMP-` asset that the test created with the asset **Delete** action (Company Admin or a role with `Assets.Delete`). The app shows "Asset archived." Requisitions, purchase orders, incidents, claims and tickets have no delete screen, so leave them and list their numbers in the run log as `TMP-` data. Do not archive seeded assets.
7. Record the result of each test as PASS, FAIL or BLOCKED, with the time in EAT.

## Accounts (from the seed scripts)

| Tenant | Account | Role |
|---|---|---|
| nanosoft | `nanosoft@asset.local` | Company Admin |
| nanosoft | `assetmanager@asset.local` | Asset Manager |
| nanosoft | `departmenthead@asset.local` | Department Head |
| nanosoft | `procurement@asset.local` | Procurement Officer |
| nanosoft | `finance@asset.local` | Finance Officer |
| nanosoft | `staff@asset.local` | Staff |
| nanosoft | `auditor@asset.local` | Auditor |
| both | `superadmin@asset.local` | Platform admin (root login) |
| nis | `nis@asset.local` | Company Admin |
| nis | `nis.assetmanager@asset.local` | Asset Manager |
| nis | `nis.departmenthead@asset.local` | Department Head |
| nis | `nis.procurement@asset.local` | Procurement Officer |
| nis | `nis.finance@asset.local` | Finance Officer |
| nis | `nis.staff@asset.local`, `nis.teacher2@asset.local`, `nis.librarian@asset.local`, `nis.labtech@asset.local`, `nis.boarding@asset.local` | Staff |
| nis | `nis.auditor@asset.local` | Auditor |

The NIS accounts come from `/workspace/lan1-temp-seed/Seed-Lan1-TempData.ps1`. If a seeded account asks for a password change at first login (migration 083), record it and ask Allan before you change anything.

Seeded role permissions (from `001_ReferenceData.sql`; a tenant can change them under Roles):

- Asset Manager: assign, transfer, return, receive, dispose, approve disposal, approve asset requests, incidents, claims create.
- Procurement Officer: purchases view, create, edit, approve; suppliers.
- Finance Officer: purchases approve, financials, claims view and edit.
- Department Head: assign, return, transfer, asset requests, approve asset requests, purchases create, incidents.
- Staff: view assets, return, request, create incidents, documents.
- Auditor: reports, audit logs, view assets, incidents, claims, depreciation, financials (read only).

## Facts from the source that the tests rely on

- Asset statuses: Requested, AwaitingApproval, Ordered, Received, InStore, Assigned, UnderMaintenance, Damaged, Lost, Stolen, Returned, Retired, Disposed.
- Assign works only for InStore, Returned or Received assets. An assigned asset must use **Transfer** or **Return**.
- A return sets the asset to **Returned** and clears the custodian. The return condition is recorded but does not change the status by itself.
- A transfer with approval enabled sets the asset to **AwaitingApproval**. A rejection restores the status that the asset had before. A cross-department transfer needs a person ("Moving an asset to another department requires selecting a person. Use Assign for a department pool (no person).").
- An incident of type Damaged, Fire damage, Water damage, Accident, Negligence or Misuse sets the asset to **Damaged**. Lost and Stolen set **Lost** and **Stolen**. Closing a Damaged incident sets the asset to **InStore**. "Written off" retires the asset unless it is Lost or Stolen.
- A maintenance ticket sets the asset to **UnderMaintenance**. On **Complete Maintenance**, "After repair" offers return to the previous owner, keep in store, or assign to a user.
- A claim needs an insured asset. Claim statuses: Draft, Submitted, UnderReview, Approved, Rejected, Settled. Settling needs an approved amount. Settling a linked claim closes the incident.
- Disposal: **Submit disposal request** on the Disposal tab. With approval on, the asset goes to AwaitingApproval. Rejection restores the earlier status.
- **Retire** (Retired assets) parks the tag and frees it. **Delete** archives the asset (soft delete). There is no restore screen for an archived asset.
- Approval Matrix changes (Settings) apply to **new** requests only.
- There is no amount-based approval limit (threshold) in the source.
- There is no physical audit or verification (stock-take) screen in the source. The Auditor uses Audit Logs, Reports and the asset Audit Trail tab.
- There is no resubmit action on a rejected requisition, transfer or disposal. A new request must be created.

## Coverage table

| Area | Test IDs | Count |
|---|---|---|
| A. Requisition, approvals, purchase order, receipt | NP-001 to NP-007, NP-010 to NP-012 | 10 |
| B. Asset requests (in-store stock) and fulfilment | NP-013 to NP-016 | 4 |
| C. Register, tag preview, assignment types | NP-017 to NP-020 | 4 |
| D. Transfer between departments: approval, rejection, resubmit | NP-022 to NP-028 | 7 |
| E. Return, including damaged and pool returns | NP-029, NP-031 to NP-033 | 4 |
| F. Maintenance and repair | NP-034, NP-035, NP-037, NP-039 | 4 |
| G. Incidents, insurance and claims | NP-040 to NP-044, NP-046 | 6 |
| H. Disposal, retire tag, archive | NP-047, NP-049, NP-050, NP-052 | 4 |
| I. Multi-step lifecycle routes | NP-053 to NP-061 | 9 |
| J. Role handoffs, permission denials, approval limits | NP-063 to NP-067 | 5 |
| K. Two tenants at the same time (nanosoft and nis) | NP-068, NP-070 to NP-073 | 5 |
| L. Replacement lifecycle and handoff tests (first replacement round) | NP-009, NP-069, NP-074 | 3 |
| M. Replacement lifecycle tests (second replacement round) | NP-008, NP-021, NP-030, NP-036, NP-038, NP-045, NP-048 | 7 |
| N. Replacement lifecycle tests (third replacement round) | NP-051, NP-062, NP-075 | 3 |
| **Total** | NP-001 to NP-075 | **75** |

Revision, 29 Dec 2026 (EAT): NP-009, NP-069 and NP-074 were replaced with new lifecycle tests (area L) because they overlapped tests in `mike-ross-75.md` (MR-038, MR-001 and MR-045). Each replacement stays in its original place in the file, under its original ID.

Revision 2, 29 Dec 2026 (EAT): NP-008, NP-021, NP-030, NP-036, NP-038, NP-045 and NP-048 were replaced with new lifecycle tests (area M) because they overlapped tests in `mike-ross-75.md` (MR-056, MR-055, MR-049, MR-054, MR-063 and MR-047). Each replacement stays in its original place in the file, under its original ID.

Revision 3, 29 Dec 2026 (EAT): NP-051, NP-062 and NP-075 were replaced with new lifecycle tests (area N) because they overlapped the existing soft-delete tests, MR-016, and MR-009/MR-075. Each replacement stays in its original place in the file, under its original ID.

Gap tests (a flow that the brief names but the source does not have): NP-052 (restore), NP-065 (approval limits), NP-066 (physical verification).

---

## A. Requisition, approvals, purchase order, receipt

### NP-001: Full purchase route from requisition to tagged, assigned asset
- **Roles:** Department Head, Procurement Officer, Asset Manager, Staff.
- **Preconditions and data:** Requisition approval is enabled for the target department. Item name `TMP-NP-001 projector`, quantity 2, justification `TMP-NP-001 classroom upgrade`. One supplier with a catalog item for the projector.
- **Steps:**
  1. Sign in as `departmenthead@asset.local`. Open **Requisitions** and click **New requisition**.
  2. In step "1. Where should the goods go?", choose **A room** and a room in the department. Note the "Approval path:" banner.
  3. In step "2. What do you need?", choose the type or sub-type, enter the item name and quantity 2.
  4. In step "3. Why and when", enter the justification. In step "4. Check and submit", submit.
  5. Confirm the message "Submitted — awaiting approval. Requisition ... is in the approval queue." Note the requisition number.
  6. Sign in as `procurement@asset.local`. Open **Pending Approvals**, filter Process, and open the requisition.
  7. Approve each stage that the configured path gives to Procurement (and Finance, if the path lists Finance, as `finance@asset.local`) with **Approve stage**.
  8. On the approved requisition, click **Record purchase order**. Choose the supplier, set order quantity 2, and save.
  9. Sign in as `assetmanager@asset.local`. On the requisition, click **Receive goods**. Set Qty received 2, Condition, Destination **Store (company custody)**, keep **Generate tags (standard tag numbers)**, and click **Receive & create assets**.
  10. On the purchase details, click **Assign these units** and assign one unit as Permanent to `staff@asset.local`.
  11. Open **Send to Bulk Label Print** and look at the label preview only.
- **Expected result:** The requisition shows Approved. The purchase orders panel shows ordered 2 of 2 and received 2, with fulfilment status "Received". Two new assets exist, In Store, with generated tags. One is Assigned to the staff user. The label preview shows the tag. Nothing is printed.
- **Why it matters:** This is the main buy-to-use route. A break at any handoff leaves stock untracked.
- **Cleanup:** Archive the two `TMP-` assets. Log the requisition and PO numbers.

### NP-002: Rejection at the first approval stage, then a new requisition
- **Roles:** Department Head, Procurement Officer.
- **Preconditions and data:** Item `TMP-NP-002 chairs`, quantity 10.
- **Steps:**
  1. As the Department Head, submit a requisition for `TMP-NP-002 chairs`.
  2. As the stage 1 approver, open the requisition, enter Rejection notes `TMP-NP-002 budget not approved`, and click **Reject**.
  3. Confirm the message "Requisition rejected."
  4. As the Department Head, open the rejected requisition and look for an edit or resubmit action.
  5. Submit a new requisition `TMP-NP-002 chairs v2` with quantity 5.
  6. As the approver, approve the new requisition.
- **Expected result:** The first requisition shows Rejected, and the rejection notes appear in the approval history. There is no resubmit action (the source has none). The **Record purchase order** button is not shown on the rejected requisition. The new requisition can be approved and then shows **Record purchase order**.
- **Why it matters:** A rejected requisition must not lead to a purchase, and the requester must be able to start again.
- **Cleanup:** Log both requisition numbers.

### NP-003: Rejection at a later stage after stage 1 approved
- **Roles:** Department Head, stage 1 approver, stage 2 approver.
- **Preconditions and data:** The target department path has at least two stages (check "Configured approval path:" on the details page). If no path has two stages, record BLOCKED with the reason. Item `TMP-NP-003 desks`.
- **Steps:**
  1. As the Department Head, submit the requisition.
  2. As the stage 1 approver, click **Approve stage** with notes `TMP-NP-003 stage1 ok`.
  3. Confirm that "Current stage:" now shows Stage 2 and the stage 2 role.
  4. As the stage 1 approver, reload the page and check that **Approve stage** is not offered.
  5. As the stage 2 approver, reject with notes `TMP-NP-003 too costly`.
  6. Open **Pending Approvals** as both approvers.
- **Expected result:** The requisition shows Rejected. The history shows the stage 1 approval and the stage 2 rejection. The requisition is no longer in Pending Approvals. No purchase order can be recorded.
- **Why it matters:** A later approver must be able to stop a request that an earlier approver passed.
- **Cleanup:** Log the requisition number.

### NP-004: Partial purchase orders and partial receipts on one requisition
- **Roles:** Department Head, Procurement Officer, Asset Manager.
- **Preconditions and data:** An approved requisition for `TMP-NP-004 tablets`, quantity 5.
- **Steps:**
  1. As Procurement, record a PO for 2 units.
  2. Open the requisition. Read "Purchase orders:", "ordered X of Y", "received" and the fulfilment badge.
  3. Record a second PO for 3 units.
  4. As the Asset Manager, receive 1 unit on the first PO.
  5. Read the requisition panel again.
  6. Receive the remaining units on both POs.
- **Expected result:** After step 2 the panel shows 1 PO, ordered 2 of 5, and "Partially ordered", and **Record purchase order** is still shown. After step 3 it shows ordered 5 of 5 and "Fully ordered". After step 4 it shows "Partially received". After step 6 it shows received 5 and "Received". Five `TMP-` assets are created.
- **Why it matters:** Split orders and deliveries are common. The counts must stay correct across several POs.
- **Cleanup:** Archive the five assets. Log the requisition and PO numbers.

### NP-005: Over-order warning when POs exceed the requisition quantity
- **Roles:** Procurement Officer, Asset Manager.
- **Preconditions and data:** An approved requisition for `TMP-NP-005 monitors`, quantity 2.
- **Steps:**
  1. As Procurement, record a PO for 2 units.
  2. Try to record another PO for 1 unit on the same requisition.
  3. If the second PO is saved, open the requisition and look for the "Over-ordered:" warning.
  4. As the Asset Manager, open **Receive goods** and look for the "Over-ordered requisition." warning.
- **Expected result:** Either the second PO is refused, or it is saved and the requisition shows "Over-ordered: ... more than requested". If saved, the receive screen warns "Check with purchasing before receiving the extra units." Record which behaviour occurs.
- **Why it matters:** Over-ordering spends money that was not approved.
- **Cleanup:** Archive any received assets. Log the numbers.

### NP-006: Receiving with a destination department or room
- **Roles:** Procurement Officer, Asset Manager.
- **Preconditions and data:** An approved requisition for `TMP-NP-006 microscope`, quantity 1, target a room in Sciences.
- **Steps:**
  1. As Procurement, record the PO.
  2. As the Asset Manager, open **Receive** for the PO.
  3. Check the default Destination.
  4. Choose **Department / room** and the target room. Receive 1 unit.
  5. Open the new asset.
- **Expected result:** The unit is created In Store with no custodian, and its Department shows the chosen room. The help text says units are created In Store with no custodian. The asset can then be assigned.
- **Why it matters:** Goods must land in the room that asked for them, without a false custodian.
- **Cleanup:** Archive the asset.

### NP-007: Serial number checks at receiving
- **Roles:** Asset Manager.
- **Preconditions and data:** A PO for `TMP-NP-007 laptop`, quantity 3, not yet received.
- **Steps:**
  1. Open **Receive** for the PO. Set Qty received 3.
  2. Enter 2 serial numbers, `TMP-NP-007-S1` and `TMP-NP-007-S2`, and submit.
  3. Enter 3 serials where two are the same, and submit.
  4. Enter 3 different serials and submit.
  5. Open each new asset.
- **Expected result:** Step 2 shows "Enter exactly 3 serial number(s), one per line, or leave serials blank". Step 3 shows "Duplicate serial number in this receipt". Step 4 creates 3 assets, each with its serial. No asset is created by the failed submits.
- **Why it matters:** Wrong serials break warranty and audit records.
- **Cleanup:** Archive the three assets.

### NP-008: Import assets from a spreadsheet, move them between rooms, then assign, transfer and return
- **Roles:** Asset Manager, Department Head.
- **Preconditions and data:** Download the import template from **Import Assets** (**Download template**). Fill three rows from row 4: `TMP-NP-008 desk 1`, `TMP-NP-008 desk 2`, `TMP-NP-008 desk 3`, with serials `TMP-NP-008-S1` to `TMP-NP-008-S3`, a category and type that exist, and a room. Leave CurrentStatus empty. Save as `.xlsx`.
- **Steps:**
  1. As `assetmanager@asset.local`, open **Assets**, **Import**, upload the file, and click **Import assets**.
  2. Confirm "Import completed: 3 assets created, 0 skipped."
  3. Open each imported asset. Confirm it is In Store with no custodian, and note its room and tag.
  4. On **Assets**, find `TMP-NP-008 desk 1` and click **Move to room**. Choose another room and confirm. Confirm "Asset moved to the selected room."
  5. Find `TMP-NP-008 desk 2` and click **Move to class**. Choose a class and confirm. Confirm "Asset moved to the selected class."
  6. Assign `TMP-NP-008 desk 1` permanently to a person in its new room.
  7. As `departmenthead@asset.local` or the Asset Manager, transfer `TMP-NP-008 desk 1` to another person. Approve it if approval is on.
  8. Return `TMP-NP-008 desk 1` with Return Condition Good.
  9. Open the **Movement history** tab of each of the three assets.
- **Expected result:** The three assets are created In Store. Desk 1 shows the new room, and desk 2 shows the class. Desk 1 then goes Assigned, Assigned to the new person, Returned. The movement history shows Import for all three, a room or class move for desk 1 and desk 2, and Assign, Transfer and Return for desk 1.
- **Why it matters:** Schools load opening stock from spreadsheets. Imported assets must follow the same room moves and custody steps as assets created by hand.
- **Cleanup:** Archive the three imported assets. Delete the local spreadsheet file.

### NP-009: Custodian asks for a return from My Assets, then the Asset Manager takes it back, repairs it and gives it to a new user
- **Roles:** Staff (custodian), Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-009 laptop` assigned permanently to `staff@asset.local`. The staff user has `Assets.View` (seeded Staff role).
- **Steps:**
  1. As `staff@asset.local`, open **My Assets** and find `TMP-NP-009 laptop`.
  2. Click **Request return** on that row.
  3. Confirm the message "Return request submitted. Asset operations will follow up."
  4. Open the asset and read its Status and Current Custodian.
  5. As `assetmanager@asset.local`, open **Notifications** and look for "Return requested: <tag>". Open it.
  6. As the Asset Manager, open the asset, open the **Audit Trail** tab, and look for "Return requested by custodian".
  7. Click **Return**, set Return Condition `RepairNeeded`, Damage Notes `TMP-NP-009 keyboard keys stick`, and click **Submit Return**.
  8. Click **Maintenance**, choose Internal repair, enter `TMP-NP-009 replace keyboard`, and click **Create Ticket**.
  9. Click **Complete repair**, set the outcome, set "After repair" to assign to a user, choose a different staff user, and click **Complete & close ticket**.
  10. As the first staff user, open **My Assets** again.
- **Expected result:** Step 2 does not change custody by itself: after step 4 the asset is still Assigned to the first staff user. The Asset Manager sees the "Return requested" notification and the audit entry. After step 7 the asset is Returned with no custodian. After step 8 it is UnderMaintenance. After step 9 it is Assigned to the new user. The first staff user no longer sees it in My Assets.
- **Why it matters:** Staff cannot process returns for the store themselves. Their request must reach asset operations, and the handback, repair and reissue must follow in order.
- **Cleanup:** Return the asset from the new user, then archive it.

### NP-010: Requisition lines with different approval paths split into a batch
- **Roles:** Department Head, the approvers of each path.
- **Preconditions and data:** Two item types whose approval paths differ (set on the category, type or sub-type). If the mixed-flow policy is Block, or no two paths differ, record BLOCKED. Items `TMP-NP-010 chair` and `TMP-NP-010 laptop`.
- **Steps:**
  1. As the Department Head, create one requisition with both items on separate lines and submit.
  2. Read the message "Submitted N requisitions (...)".
  3. Open the **Batch** link on one requisition.
  4. Approve one requisition in the batch and reject the other.
  5. Open the batch page again.
- **Expected result:** If the policy splits, two requisitions are created and linked in one batch. The batch page says each one is approved separately. The two requisitions show different statuses after step 4. If the policy blocks, the form shows "These items use different approval paths ... submit them separately." and nothing is created.
- **Why it matters:** One item must not be approved by the wrong path because it was sent with another item.
- **Cleanup:** Log the batch and requisition numbers.

### NP-011: Approval Matrix change does not change a requisition already pending
- **Roles:** Company Admin, Department Head, Procurement Officer.
- **Preconditions and data:** Note the current Requisition approval settings before the test. Requisition `TMP-NP-011 cabinet`.
- **Steps:**
  1. As the Department Head, submit the requisition. Note "Configured approval path:".
  2. As the Company Admin, open **Settings**, **Approval Matrix**, and change the Stage 1 role for Requisition (for example to Finance Officer). Save.
  3. Open the pending requisition and read the configured path and current stage.
  4. As the original stage 1 approver, approve it.
  5. As the Department Head, submit a new requisition `TMP-NP-011 cabinet v2` and read its path.
  6. As the Company Admin, restore the original settings.
- **Expected result:** The pending requisition keeps its original path ("Changes apply to new requests only."). The new requisition uses the new path. The settings are restored at the end.
- **Why it matters:** A settings change must not strand or reroute requests that are already in progress.
- **Cleanup:** Confirm the Approval Matrix is back to its original state. Log the requisitions.

### NP-012: Auto-approve path goes straight to purchase order
- **Roles:** Department Head or Staff who can create requisitions, Procurement Officer.
- **Preconditions and data:** A department or room whose requisition flow mode is Auto-approve. If none exists, record BLOCKED. Do not change flow settings without Allan. Item `TMP-NP-012 whiteboard`.
- **Steps:**
  1. Submit a requisition for that target.
  2. Open the requisition details.
  3. As Procurement, click **Record purchase order** and save a PO.
- **Expected result:** The requisition is Approved without a pending stage. **Record purchase order** is shown. The PO is saved.
- **Why it matters:** Auto-approve targets must not wait for an approver who does not exist.
- **Cleanup:** Log the numbers.

---

## B. Asset requests (in-store stock) and fulfilment

### NP-013: Staff request, rejection with reason, new request, approval and fulfilment
- **Roles:** Staff, Asset Manager.
- **Preconditions and data:** An In Store asset `TMP-NP-013 headset` in a category that the staff user can request.
- **Steps:**
  1. As `staff@asset.local`, open **Asset Requests**, create a request for the headset, and submit.
  2. As `assetmanager@asset.local`, open the request, leave "Rejection reason" empty, and click **Reject request**.
  3. Enter the reason `TMP-NP-013 not for this role` and reject.
  4. As Staff, open the rejected request and read the review notes.
  5. As Staff, submit a new request for the same asset.
  6. As the Asset Manager, click **Approve request**, then under "How to fulfil" choose "Assign it to the user", pick the asset, and fulfil.
- **Expected result:** Step 2 is refused with "Rejection notes are required." Step 3 sets Rejected. Step 6 shows "Asset request fulfilled and asset assigned." The asset is Assigned to the staff user. The request shows Fulfilled.
- **Why it matters:** Staff must see why a request failed and be able to ask again.
- **Cleanup:** Return the asset, then archive it.

### NP-014: Approved request with no stock leads to a purchase requisition
- **Roles:** Staff, Asset Manager, Department Head or Procurement Officer.
- **Preconditions and data:** A category with no In Store asset. Request justification `TMP-NP-014 camera`.
- **Steps:**
  1. As Staff, submit an asset request for that category.
  2. As the Asset Manager, approve it.
  3. On the request details, read the "Procurement" section and the text "No in-store assets match this department and category."
  4. Click **Create purchase requisition**.
  5. Complete and submit the requisition with item `TMP-NP-014 camera`.
  6. Follow NP-001 steps 6 to 9 to approve, order and receive.
  7. Fulfil the asset request with the new asset.
- **Expected result:** The requisition is created from the request. After receipt, the new asset is In Store and can fulfil the request. The request shows Fulfilled.
- **Why it matters:** This links the request route to the purchase route when stock is missing.
- **Cleanup:** Return and archive the asset. Log the request and requisition numbers.

### NP-015: Fulfil a room-target request as a pool, then return it
- **Roles:** Staff or Department Head, Asset Manager.
- **Preconditions and data:** An asset request with target "Room" for a room. An In Store asset `TMP-NP-015 fan`.
- **Steps:**
  1. Submit the room-target request and approve it as the Asset Manager.
  2. Under "How to fulfil", choose "Assign it to the room (...)" and fulfil.
  3. Open the asset. Read Status and Current Custodian.
  4. Click **Return**. Read the "Returned by" help text. Submit with Return Condition Good.
- **Expected result:** The asset is Assigned with no custodian (room or department pool). The return form says the asset has no custodian on record and lets you pick any active user. After the return the asset is Returned.
- **Why it matters:** Room assets have no person, so returns must still work.
- **Cleanup:** Archive the asset.

### NP-016: Fulfil with "Receive into store" keeps the asset unassigned
- **Roles:** Staff, Asset Manager.
- **Preconditions and data:** An approved asset request and an In Store asset `TMP-NP-016 keyboard`.
- **Steps:**
  1. As the Asset Manager, open the approved request.
  2. Choose "Receive into store (asset stays in store, no assignee)" and fulfil.
  3. Open the asset.
  4. As Staff, open **My Assets**.
- **Expected result:** The message is "Asset request fulfilled. The asset was received into store with no assignee." The asset stays In Store with no custodian. It is not in the staff user's My Assets.
- **Why it matters:** A request can be closed without giving custody, and the asset must stay available.
- **Cleanup:** Archive the asset.

---

## C. Register, tag preview, assignment types

### NP-017: Register, preview the label, assign permanently, and check the trail
- **Roles:** Asset Manager, Staff.
- **Preconditions and data:** New asset `TMP-NP-017 laptop`, serial `TMP-NP-017-S1`, a category, type and sub-type.
- **Steps:**
  1. As the Asset Manager, open **Assets**, **Create**, fill the form, and click **Create Asset**.
  2. Open the asset. Confirm Status In Store and a system tag.
  3. Open **Print label**. Look at the preview only. Do not click **Print to Zebra** or **Print label**.
  4. Click **Assign**. Set Assignment Type Permanent, To Department, To User = staff, and click **Assign Asset**.
  5. Open the tabs **Assignment / Custody History**, **Movement history** and **Audit Trail**.
  6. As Staff, open **My Assets**.
- **Expected result:** The asset is Assigned to the staff user. The custody history shows Assigned. The movement history shows an Assign movement. The staff user sees the asset in My Assets. Nothing is printed.
- **Why it matters:** Registration and first custody must be traceable from the start.
- **Cleanup:** Return and archive the asset.

### NP-018: Temporary assignment, overdue return date, then return
- **Roles:** Asset Manager.
- **Preconditions and data:** In Store asset `TMP-NP-018 camera`. Expected return date 30 Dec 2026 (tomorrow).
- **Steps:**
  1. Assign the asset as Temporary with the expected return date.
  2. Open **Assignments** and find the asset.
  3. Return the asset with Return Condition Good.
  4. Open the asset and the Assignments list again.
- **Expected result:** The assignment is Temporary and shows the expected return date. After the return, the asset is Returned and the assignment is closed. (The single rule "temporary assignment requires expected return date" is already covered by existing tests; this test follows the full temporary loan to its return.)
- **Why it matters:** Loans must close when the item comes back.
- **Cleanup:** Archive the asset.

### NP-019: Department pool assignment, then transfer to a person
- **Roles:** Asset Manager, Department Head.
- **Preconditions and data:** In Store asset `TMP-NP-019 projector`.
- **Steps:**
  1. Assign the asset with Assignment Type "Department pool" and a target department, with no user.
  2. Open the asset. Read Status and Current Custodian.
  3. Click **Transfer**. Choose a person in the same department as To User, and click **Submit Transfer**.
  4. If approval is on, approve the transfer as the configured approver (not the requester).
  5. Open the asset.
- **Expected result:** After step 2 the asset is Assigned with no custodian. After the transfer the asset is Assigned to the chosen person. The custody history shows Assigned, then Transferred.
- **Why it matters:** Pool assets are later given to a person, and the history must show the change.
- **Cleanup:** Return and archive the asset.

### NP-020: Assign is blocked while a transfer is pending
- **Roles:** Asset Manager, transfer approver.
- **Preconditions and data:** An asset `TMP-NP-020 laptop` assigned to Staff. Transfer approval is enabled.
- **Steps:**
  1. Submit a transfer of the asset to another user.
  2. Confirm the asset shows AwaitingApproval.
  3. Try to open **Assign** for the asset, or open the Assign URL directly.
  4. As the approver, reject the transfer with a reason.
  5. Open the asset.
- **Expected result:** Step 3 is blocked with "This asset has a pending approval. Resolve it before assigning custody." or the Assign action is not shown. After the rejection the asset is Assigned to the original custodian again.
- **Why it matters:** Custody must not change while an approval is open.
- **Cleanup:** Return and archive the asset.

### NP-021: Room-to-room moves of store stock, blocked while assigned, allowed again after return
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-021 projector` In Store, in a room. Two other rooms or classes that the move rules allow.
- **Steps:**
  1. As `assetmanager@asset.local`, on **Assets**, click **Move to room** for the asset, choose the second room, and confirm.
  2. Click **Move to class**, choose a class, and confirm.
  3. Assign the asset permanently to a person.
  4. On **Assets**, look for **Move to room** on the assigned asset. If it is shown, try the move.
  5. Return the asset with Return Condition Good.
  6. Click **Move to room** and move it back to the first room.
  7. Open the asset's **Movement history** tab.
- **Expected result:** Steps 1 and 2 move the asset, with "Asset moved to the selected room." and "Asset moved to the selected class." In step 4 the move is hidden, or refused with "This asset is assigned to a custodian. Use Transfer to move custody first." After the return, step 6 moves the asset. The movement history shows the room move, the class move, Assign, Return and the last room move, in order.
- **Why it matters:** Store stock moves between rooms often. The room record must stay correct, and an asset in someone's hands must move only through Transfer.
- **Cleanup:** Archive the asset.

## D. Transfer between departments: approval, rejection, resubmit

### NP-022: Cross-department transfer with approval by the receiving side
- **Roles:** Asset Manager, transfer approver (not the requester).
- **Preconditions and data:** Asset `TMP-NP-022 laptop` assigned to a user in Department A. Transfer approval enabled.
- **Steps:**
  1. As the Asset Manager, click **Transfer** on the asset.
  2. Choose To Department = Department B and a To User in Department B.
  3. If "Department choice required." appears, choose **Move**.
  4. Enter Reason `TMP-NP-022 moved to B` and click **Submit Transfer**.
  5. Confirm "Transfer request submitted for approval."
  6. As the approver, open the asset, **Assignment / Custody History**, "Pending Transfer Requests", and click **Approve Transfer**.
  7. Open the asset.
- **Expected result:** After step 4 the asset is AwaitingApproval. After approval, the asset is Assigned to the Department B user, and Department shows Department B. The custody history shows Transferred. The requester gets a "Transfer approved" notification.
- **Why it matters:** Department moves change who is responsible for the asset.
- **Cleanup:** Return and archive the asset.

### NP-023: Transfer rejected, then submitted again and approved
- **Roles:** Asset Manager, transfer approver.
- **Preconditions and data:** Asset `TMP-NP-023 tablet` assigned to Staff. Transfer approval enabled.
- **Steps:**
  1. Submit a transfer to another user.
  2. As the approver, leave "Reason for rejection" empty and click **Reject Transfer**.
  3. Enter `TMP-NP-023 wrong person` and click **Reject Transfer**.
  4. Open the asset. Read Status and Current Custodian.
  5. Submit a new transfer to the correct user.
  6. As the approver, approve it.
- **Expected result:** Step 2 does not submit (the reason is required). Step 3 shows "Transfer request rejected." The asset returns to Assigned with the original custodian. The second transfer is approved and the custodian changes. The history shows the rejected and the approved transfer.
- **Why it matters:** A rejection must not lose the original custody, and a corrected request must work.
- **Cleanup:** Return and archive the asset.

### NP-024: Cross-department transfer without a person is refused
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-024 chair` assigned to a user in Department A.
- **Steps:**
  1. Click **Transfer**.
  2. Choose To Department = Department B and leave To User empty.
  3. Click **Submit Transfer**.
  4. Choose a To User in Department B and submit again.
- **Expected result:** Step 3 is refused with "Moving an asset to another department requires selecting a person. Use Assign for a department pool (no person)." Step 4 submits.
- **Why it matters:** A department move without a person would leave the asset without a clear owner.
- **Cleanup:** Reject any pending transfer, return and archive the asset.

### NP-025: A second transfer while one is pending is refused
- **Roles:** Asset Manager, Department Head.
- **Preconditions and data:** Asset `TMP-NP-025 laptop` assigned. Transfer approval enabled.
- **Steps:**
  1. As the Asset Manager, submit a transfer.
  2. As the Department Head (or the Asset Manager), try to submit another transfer for the same asset.
  3. As the approver, approve the first transfer.
- **Expected result:** Step 2 is refused with "A transfer request is already pending approval for this asset." Only one pending transfer is listed on the asset.
- **Why it matters:** Two open transfers could send the asset to two places.
- **Cleanup:** Return and archive the asset.

### NP-026: Transfer target is no longer valid at approval ("Reject and resubmit")
- **Roles:** Asset Manager, Company Admin, transfer approver.
- **Preconditions and data:** Asset `TMP-NP-026 phone` assigned to user X. A pending transfer to user Y.
- **Steps:**
  1. Submit the transfer to user Y.
  2. As the Company Admin, make user Y inactive (Users, edit, inactive). If this is not allowed on LAN1, record BLOCKED.
  3. As the approver, click **Approve Transfer**.
  4. As the approver, reject the transfer.
  5. As the Company Admin, make user Y active again.
- **Expected result:** Step 3 is refused (for example "Selected user was not found or is inactive." or a "Reject and resubmit" message). The asset stays AwaitingApproval until the rejection. After step 4 the asset is Assigned to user X again.
- **Why it matters:** An approval must not give custody to a user who can no longer hold it.
- **Cleanup:** Confirm user Y is active. Return and archive the asset.

### NP-027: Transfer with missing accessories and damage notes
- **Roles:** Asset Manager, transfer approver.
- **Preconditions and data:** Asset `TMP-NP-027 laptop` assigned to Staff, with a charger.
- **Steps:**
  1. Click **Transfer**. Choose a new user.
  2. Fill Condition Before `Good`, Condition After `Fair`, tick **Missing Accessories**, and enter Damage Notes `TMP-NP-027 charger missing`.
  3. Submit, and approve if needed.
  4. Open the custody history and movement history.
- **Expected result:** The transfer is recorded with the conditions, the missing accessories flag and the damage notes. The asset is Assigned to the new user. The status does not change to Damaged only because of the notes (record what happens).
- **Why it matters:** Handover condition is evidence when an accessory is lost.
- **Cleanup:** Return and archive the asset.

### NP-028: Transfer approval in two stages
- **Roles:** Asset Manager, stage 1 approver, stage 2 approver.
- **Preconditions and data:** Transfer approval with two stages. If only one stage is configured, record BLOCKED. Do not change the Approval Matrix without Allan. Asset `TMP-NP-028 laptop` assigned.
- **Steps:**
  1. Submit a transfer.
  2. As the stage 1 approver, click **Approve Transfer**.
  3. Read "Awaiting Stage:" on the pending transfer.
  4. As the stage 2 approver, click **Approve Transfer**.
  5. Check the requester's **Notifications**.
- **Expected result:** After step 2 the transfer is still pending at Stage 2, and the asset stays AwaitingApproval. After step 4 the asset is Assigned to the new user. The requester gets "Transfer stage approved" and then "Transfer approved".
- **Why it matters:** Multi-stage approval must not apply the transfer too early.
- **Cleanup:** Return and archive the asset.

---

## E. Return, including damaged and pool returns

### NP-029: Return with condition Damaged, then repair
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-029 laptop` assigned to Staff.
- **Steps:**
  1. Click **Return**.
  2. Set Return Condition Damaged and Damage Notes `TMP-NP-029 screen cracked`. Click **Submit Return**.
  3. Confirm "Return logged." Read the asset Status.
  4. Click **Maintenance**, choose Corrective, enter the issue, and click **Create Ticket**.
  5. Click **Complete repair**, set "After repair" to keep in store, and click **Complete & close ticket**.
- **Expected result:** After step 2 the asset is Returned and has no custodian. Record whether the status shows Damaged (the return service sets Returned and stores the condition). Step 4 sets UnderMaintenance. Step 5 sets In Store. The return record keeps the damage notes.
- **Why it matters:** Damaged returns must be visible so that broken items are not reissued.
- **Cleanup:** Archive the asset.

### NP-030: Transfer and return through the mobile wizards, with approval and a repair
- **Roles:** Asset Manager, transfer approver.
- **Preconditions and data:** Asset `TMP-NP-030 tablet` assigned to a staff user. Use a narrow browser window (phone width) so the mobile **Transfer** and **Return** buttons show.
- **Steps:**
  1. As `assetmanager@asset.local`, open the asset and click the mobile **Transfer** button. The "Transfer (mobile)" wizard opens.
  2. On step "1 Destination", choose the target department and person. Click **Next**.
  3. On step "2 Details", enter Reason `TMP-NP-030 moved to new team`. Click **Submit transfer**.
  4. If approval is on, approve the transfer as the approver (not the requester).
  5. As the Department Head or Asset Manager, report a Damaged incident on the asset.
  6. Create a Corrective maintenance ticket and complete it with return to the previous owner.
  7. Open the asset and click the mobile **Return** button. The "Return (mobile)" wizard opens.
  8. On step "1 Parties", check Returned by and choose Received By. Click **Next**.
  9. On step "2 Condition", set Return Condition Good and Return Date 29 Dec 2026. Click **Complete return**.
  10. Open the custody history.
- **Expected result:** The wizard transfer gives the same result as the desktop form: AwaitingApproval, then Assigned to the new person. After the repair, the asset is Assigned to the person who had it before the repair. The wizard return shows "Return logged.", and the asset is Returned with no custodian. The custody history shows Transferred, the maintenance steps and Returned.
- **Why it matters:** Staff and managers often work from phones. The mobile wizards must follow the same rules as the desktop forms.
- **Cleanup:** Archive the asset.

### NP-031: Receiving user must belong to the asset department
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-031 laptop` assigned, in Department A. A user in Department B.
- **Steps:**
  1. Click **Return**.
  2. Read the text "Receiving users are limited to ...".
  3. If the Department B user can be chosen, choose it and submit.
  4. Choose a Department A user as Received By and submit.
- **Expected result:** The list shows only Department A users, or step 3 is refused with "Receiving user must belong to the asset's department." Step 4 succeeds.
- **Why it matters:** The store that receives the asset must be the one responsible for it.
- **Cleanup:** Archive the asset.

### NP-032: Return of an asset that is under maintenance
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-032 laptop` assigned to Staff.
- **Steps:**
  1. Create a maintenance ticket for the asset.
  2. Confirm the status UnderMaintenance.
  3. Click **Return** and submit with Return Condition Good.
  4. Open the asset and the open ticket.
- **Expected result:** The return is accepted (the source allows assigned or under-maintenance assets). Record the final status and whether the ticket stays open. If the ticket stays open while the asset is Returned, record it as a finding.
- **Why it matters:** An open repair and a return at the same time can leave the status unclear.
- **Cleanup:** Complete or close the ticket if possible, then archive the asset.

### NP-033: Staff returns an asset, and the asset can be assigned again
- **Roles:** Staff, Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-033 headset` assigned to `staff@asset.local`.
- **Steps:**
  1. As Staff, open **My Assets**, open the asset, and click **Return** if it is shown. If Staff cannot open Return, record it and do the return as the Asset Manager.
  2. Submit the return with Return Condition Good.
  3. As the Asset Manager, assign the Returned asset to another user.
- **Expected result:** The asset becomes Returned. The Returned asset can be assigned again (Returned is an assignable status). It becomes Assigned to the new user.
- **Why it matters:** Returned stock must go back into use.
- **Cleanup:** Return and archive the asset.

---

## F. Maintenance and repair

### NP-034: Repair completed and returned to the previous owner
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-034 laptop` assigned to Staff.
- **Steps:**
  1. Click **Maintenance**, choose Internal repair, enter `TMP-NP-034 battery`, and click **Create Ticket**.
  2. Confirm "Maintenance ticket created." and status UnderMaintenance. Note the ticket number (MT-...).
  3. Click **Complete repair**.
  4. Set "Returned from repair date", "Repair outcome" `TMP-NP-034 battery replaced`, "After repair" = return to previous owner, and a condition after repair.
  5. Click **Complete & close ticket**.
- **Expected result:** "Maintenance ticket completed." The asset is Assigned to the staff user again. The ticket shows Completed.
- **Why it matters:** After repair, the asset should go back to the person who had it.
- **Cleanup:** Return and archive the asset.

### NP-035: Repair completed and assigned to a new user
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-035 laptop` assigned to Staff.
- **Steps:**
  1. Create a Vendor repair ticket.
  2. Complete it with "After repair" = assign to a user.
  3. Choose "Assign to department" and "Assign to user" (a different user), and add handover notes.
  4. Click **Complete & close ticket**.
- **Expected result:** The asset is Assigned to the new user. The custody history shows the maintenance completion and the new assignment.
- **Why it matters:** A repaired asset can go to a new owner, and the change must be recorded.
- **Cleanup:** Return and archive the asset.

### NP-036: Department Head assigns department stock, the user reports damage, repair, return and reassign inside the department
- **Roles:** Department Head, Staff, Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-036 laptop` In Store, registered to the Department Head's department.
- **Steps:**
  1. As `departmenthead@asset.local`, open **Department Assets** ("Assets registered to your department.") and find the asset.
  2. Open it and click **Assign**. Assign it permanently to `staff@asset.local`.
  3. As `staff@asset.local`, open **My Assets**, click **Report issue**, choose Damaged, and submit with `TMP-NP-036 screen flickers`.
  4. Confirm the asset is Damaged.
  5. As `assetmanager@asset.local`, create an Internal repair ticket for the asset.
  6. Complete the ticket with return to the previous owner and condition Good.
  7. As the Department Head, open **Department Assets**, open the asset, and click **Return**. Submit with Return Condition Good.
  8. As the Department Head, assign the Returned asset as a department pool to the same department.
  9. Open the custody history.
- **Expected result:** Step 2 assigns the asset to the staff user. Step 6 gives it back to the staff user. Step 7 makes it Returned. Step 8 makes it Assigned with no custodian (department pool). The Department Head sees the asset in Department Assets at each step. The custody history shows each change.
- **Why it matters:** Department Heads manage their own department's stock. Their handoffs with staff and the Asset Manager must keep custody correct.
- **Cleanup:** Return the pool asset, then archive it as Company Admin or Asset Manager if allowed. Otherwise log it.

### NP-037: Return to previous owner fails when that user is inactive
- **Roles:** Asset Manager, Company Admin.
- **Preconditions and data:** Asset `TMP-NP-037 laptop` assigned to a `TMP-` user. If no `TMP-` user can be created, record BLOCKED.
- **Steps:**
  1. Create a maintenance ticket.
  2. As the Company Admin, make the `TMP-` user inactive.
  3. Complete the ticket with return to previous owner.
  4. Complete it with keep in store.
- **Expected result:** Step 3 is refused with "The previous owner is no longer active. Assign the asset to another user instead." The ticket stays open. Step 4 completes it and the asset is In Store.
- **Why it matters:** An asset must not be given back to a user who has left.
- **Cleanup:** Archive the asset. Leave the `TMP-` user inactive and log it.

### NP-038: Insurance policy added and renewed, then the asset is assigned, damaged, repaired and returned
- **Roles:** Asset Manager, Staff.
- **Preconditions and data:** Asset `TMP-NP-038 laptop` In Store. Policy `TMP-NP-038-POL`, start 1 Jan 2026, end 31 Dec 2026.
- **Steps:**
  1. As `assetmanager@asset.local`, open the asset, **Insurance / Claims**, click **Add policy**, fill the policy, and click **Save policy**. Confirm "Insurance policy created."
  2. Click **Edit** on the policy, change the end date to 31 Dec 2027, and click **Save changes**. Confirm "Insurance policy updated."
  3. Confirm the Insurance / Claims tab shows the policy with end date 31 Dec 2027.
  4. Assign the asset permanently to `staff@asset.local`.
  5. As Staff, open **My Assets**, click **Report issue**, choose Accident, and submit `TMP-NP-038 dropped`.
  6. Confirm the asset is Damaged.
  7. As the Asset Manager, create an Internal repair ticket and complete it with return to the previous owner.
  8. Return the asset with Return Condition Good.
  9. Open the Insurance / Claims tab again, and open **Reports** and preview "Insurance Coverage" if it is listed.
- **Expected result:** The policy is saved and shows the renewed end date through the whole route. The asset goes In Store, Assigned, Damaged, Assigned to the staff user after repair, Returned. The policy is still listed after the return. If the Insurance Coverage report is available, record whether the asset appears with the renewed end date.
- **Why it matters:** Cover must stay attached to the asset while custody and condition change, so a later claim can be made.
- **Cleanup:** Archive the asset.

### NP-039: Preventive maintenance on an in-store asset and keep in store
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-039 generator` In Store.
- **Steps:**
  1. Create a Preventive ticket.
  2. Open **View ticket** and read the status Open.
  3. Complete it with keep in store and condition Good.
  4. Assign the asset.
- **Expected result:** The asset is UnderMaintenance during the ticket and In Store after. It can then be assigned. The Maintenance tab lists the ticket.
- **Why it matters:** Store stock also gets serviced and must return to stock.
- **Cleanup:** Return and archive the asset.

---

## G. Incidents, insurance and claims

### NP-040: Damage incident, claim, settlement, and asset back in store
- **Roles:** Department Head, Asset Manager, Finance Officer.
- **Preconditions and data:** Asset `TMP-NP-040 laptop` assigned to Staff, with an insurance policy `TMP-NP-040-POL`.
- **Steps:**
  1. As the Department Head, click **Incident**, choose Damaged, severity Medium, enter the description, and click **Submit Incident**.
  2. Confirm the asset status Damaged.
  3. As the Asset Manager, open **Insurance / Claims** and click **Initiate claim**. Link the incident, set the insurer, and click **Create Claim**.
  4. Confirm "Claim initiated." and status Submitted. Open the incident and read its resolution status.
  5. As `finance@asset.local`, open the claim, set Claim status Under review, then Approved, and click **Update claim** each time.
  6. Set Settled without an approved amount and click **Update claim**.
  7. Set Settled with approved amount 15000 and click **Update claim**.
  8. Open the incident and the asset.
- **Expected result:** Step 6 is refused with "Approved amount is required when settling a claim." After step 7 the claim is Settled, the incident is Closed, and the asset is In Store. The claim shows the approved amount.
- **Why it matters:** Insurance recovery must close the incident and put the asset back in use correctly.
- **Cleanup:** Archive the asset. Log the incident and claim numbers.

### NP-041: Claim refused for an asset without insurance
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-041 chair` with no policy.
- **Steps:**
  1. Open the asset, **Insurance / Claims**.
  2. Click **Initiate claim** if shown, fill the form, and submit. If not shown, open the claim Create URL for the asset.
- **Expected result:** The claim is refused with "Claims can only be created for insured assets."
- **Why it matters:** A claim on an uninsured asset cannot be paid and pollutes claim reports.
- **Cleanup:** Archive the asset.

### NP-042: Lost incident, then written off
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-042 tablet` assigned to Staff.
- **Steps:**
  1. Report an incident of type Lost.
  2. Confirm the asset status Lost.
  3. Try to assign or transfer the asset.
  4. Open the incident, set Resolution status "Written off", and click **Update status**.
  5. Open the asset.
- **Expected result:** Step 3 is blocked ("This asset cannot be assigned in its current status." or the action is hidden). Record the status after step 4: the source does not retire a Lost asset on "Written off". Record what the screen shows.
- **Why it matters:** Lost assets must not be reassigned, and write-off must be clear.
- **Cleanup:** Archive the asset if possible.

### NP-043: Closing an incident is blocked while a linked claim is open
- **Roles:** Asset Manager, Finance Officer.
- **Preconditions and data:** Insured asset `TMP-NP-043 laptop` with a Damaged incident and a linked claim in Submitted.
- **Steps:**
  1. Open the incident and set Resolution status Closed. Click **Update status**.
  2. As Finance, reject the claim.
  3. Close the incident again.
- **Expected result:** Step 1 is refused (the page says "Closing an incident requires all linked claims to be settled or rejected."). After the claim is rejected, step 3 closes the incident, and the damaged asset goes to In Store.
- **Why it matters:** An incident must not close before the insurance outcome is known.
- **Cleanup:** Archive the asset.

### NP-044: A second active claim on the same incident is refused
- **Roles:** Asset Manager.
- **Preconditions and data:** Insured asset with an incident and one active claim.
- **Steps:**
  1. Click **Initiate claim**, link the same incident, and submit.
  2. Reject the first claim.
  3. Create a new claim for the same incident.
- **Expected result:** Step 1 is refused with "An active claim already exists for this incident." Step 3 is accepted after the rejection.
- **Why it matters:** Duplicate claims can lead to double payment.
- **Cleanup:** Archive the asset.

### NP-045: Supplier repair with documents, kept in store, reassigned, then retired at end of life
- **Roles:** Asset Manager, Company Admin.
- **Preconditions and data:** Asset `TMP-NP-045 printer` assigned to a staff user. A small PDF file named `TMP-NP-045-repair-quote.pdf`.
- **Steps:**
  1. As `assetmanager@asset.local`, create a Vendor repair ticket for the asset with issue `TMP-NP-045 paper jam`.
  2. Open the asset, **Documents** tab, click **Upload documents**, choose the PDF, and upload it. Confirm "Document uploaded successfully."
  3. Download the document and confirm it opens.
  4. Complete the ticket with keep in store and condition Fair.
  5. Confirm the asset is In Store with no custodian.
  6. Assign it permanently to another staff user.
  7. Return it with Return Condition `BeyondRepair` and notes `TMP-NP-045 beyond repair`.
  8. As a role with `Assets.RetireTag`, click **Retire**, choose a reason, tick the confirmation, and click **Retire**.
  9. Open **Retired assets** and search for the asset.
- **Expected result:** The document is listed on the Documents tab and can be downloaded. After step 4 the asset is In Store. It is then Assigned, Returned and Retired. It appears in Retired assets. Record whether the document is still visible on the retired record.
- **Why it matters:** Repair quotes and invoices are evidence for cost and retirement decisions, and must stay with the asset.
- **Cleanup:** Log the retired asset.

### NP-046: Stolen incident with a police reference, then claim rejected
- **Roles:** Staff, Asset Manager, Finance Officer.
- **Preconditions and data:** Insured asset `TMP-NP-046 phone` assigned to Staff.
- **Steps:**
  1. As Staff, report an incident of type Stolen with a damage photo (optional).
  2. Confirm the asset status Stolen.
  3. As the Asset Manager, open the incident and add a police reference if the field can be edited. Create a linked claim.
  4. As Finance, reject the claim.
  5. Open the incident and the asset.
- **Expected result:** The asset is Stolen. After the claim is rejected, the incident goes back to Open (the source sets Open when no other active claim exists). The asset stays Stolen. Record the result.
- **Why it matters:** A rejected theft claim must not make the asset look available.
- **Cleanup:** Archive the asset if possible.

---

## H. Disposal, retire tag, archive

### NP-047: Disposal request rejected, then requested again and approved
- **Roles:** Asset Manager, disposal approver (not the requester).
- **Preconditions and data:** Asset `TMP-NP-047 printer` In Store. Disposal approval enabled.
- **Steps:**
  1. Open the asset, **Disposal** tab. Choose Method Scrap, enter Reason `TMP-NP-047 broken`, and click **Submit disposal request**.
  2. Confirm "Disposal request submitted for approval." and status AwaitingApproval.
  3. As the approver, enter Rejection notes `TMP-NP-047 still usable` and click **Reject disposal**.
  4. Confirm "Disposal request rejected." and that the asset is In Store again.
  5. Submit a new disposal request with Method Scrap.
  6. As the approver, enter a disposal amount and click **Approve disposal**.
- **Expected result:** The first request is rejected and the asset returns to its earlier status. The second request is approved: "Disposal approved and asset marked as disposed." The tab shows "This asset has been disposed." The approval history shows both requests.
- **Why it matters:** Disposal is final, so a rejection and a later approval must both be correct.
- **Cleanup:** The disposed asset stays as a record. Log it.

### NP-048: Group move of store stock to a room, then pool assignment, transfer to a person, damage and disposal
- **Roles:** Asset Manager, disposal approver.
- **Preconditions and data:** Three In Store assets `TMP-NP-048 chair 1`, `TMP-NP-048 chair 2`, `TMP-NP-048 chair 3`, in company custody or a room.
- **Steps:**
  1. As `assetmanager@asset.local`, open **Assets**, select the three chairs, and use the group **Move to room** action. Choose a room and confirm.
  2. Read "Group move completed: X moved, Y skipped."
  3. Assign chair 1 as a department pool to that room or its department.
  4. Transfer chair 1 to a person. Approve it if approval is on.
  5. As the Department Head or Asset Manager, report a Damaged incident on chair 1.
  6. Return chair 1 if it is still held (record whether Return is allowed while Damaged).
  7. Open the **Disposal** tab of chair 1, submit a disposal request with Method Scrap, and have the disposal approver (not the requester) approve it.
  8. Assign chair 2 to a person.
  9. Open **Movements** and filter by the three tags.
- **Expected result:** Step 2 shows "3 moved, 0 skipped", and all three chairs are in the chosen room. Chair 1 goes pool Assigned, Assigned to the person, Damaged, then Disposed. Chair 2 is Assigned. The movement history shows the room moves for all three and the later custody changes.
- **Why it matters:** Furniture is moved and issued in groups. A group move must not break the later lifecycle of each unit.
- **Cleanup:** Return chair 2 and archive chair 2 and chair 3. Log the disposed chair 1.

### NP-049: Disposal refused while a transfer is pending
- **Roles:** Asset Manager.
- **Preconditions and data:** Assigned asset `TMP-NP-049 laptop` with a pending transfer.
- **Steps:**
  1. Submit a transfer.
  2. Open the Disposal tab and submit a disposal request.
  3. Reject the transfer.
  4. Submit the disposal request again.
- **Expected result:** Step 2 is refused with "This asset has another approval workflow in progress. Resolve that request before submitting disposal." Step 4 is accepted.
- **Why it matters:** Two approvals on one asset can conflict.
- **Cleanup:** Reject the disposal if it is pending, then return and archive the asset.

### NP-050: Retire an asset and free its tag
- **Roles:** A role with `Assets.RetireTag` (Company Admin).
- **Preconditions and data:** Asset `TMP-NP-050 chair` In Store. Note its tag.
- **Steps:**
  1. Open the asset and click **Retire**.
  2. Click **Retire** without a reason.
  3. Choose a reason, tick "I confirm this asset should be retired and its tag freed.", and click **Retire**.
  4. Open **Retired assets** and search for the tag.
  5. Try to assign or transfer the retired asset.
- **Expected result:** Step 2 shows a validation error. Step 3 retires the asset. It appears in Retired assets with the reason. Assign and transfer are not available.
- **Why it matters:** Retired tags are reused, so the retired record must stay traceable.
- **Cleanup:** Log the retired asset.

### NP-051: Asset photo kept through assignment, transfer, damage, repair and return
- **Roles:** Asset Manager, Staff, transfer approver.
- **Preconditions and data:** New asset `TMP-NP-051 laptop`, serial `TMP-NP-051-S1`. A small JPG or PNG photo `TMP-NP-051-photo.jpg` (within the photo size limit).
- **Steps:**
  1. As `assetmanager@asset.local`, create the asset with **Create Asset** and open it.
  2. Click **Add or change the photo**, upload the photo on the Edit page, and save.
  3. Open the asset. Confirm the photo thumbnail shows. Hover over or tap it and confirm the full photo opens.
  4. Assign the asset permanently to `staff@asset.local`.
  5. Transfer it to another person. Approve the transfer if approval is on.
  6. As the Department Head or Asset Manager, report a Damaged incident.
  7. Create a Corrective maintenance ticket and complete it with return to the previous owner.
  8. Return the asset with Return Condition Good.
  9. Open the asset after each step from step 4 to step 8 and check the photo.
  10. As Staff, open **My Assets** while the asset is assigned and check the photo column.
- **Expected result:** The photo stays on the asset through Assigned, the transfer, Damaged, the repair and Returned. The thumbnail and the full view show the same photo. The photo column in My Assets shows it while the asset is assigned.
- **Why it matters:** The photo helps staff identify the asset at each handover. A lifecycle change must not lose it.
- **Cleanup:** Archive the asset.

### NP-052 (GAP): Restore an archived asset
- **Roles:** Company Admin.
- **Preconditions and data:** The archived asset from NP-051.
- **Steps:**
  1. Look in **Assets**, **Retired assets**, **Settings** and the asset URL for a restore or unarchive action.
  2. Record what you find.
- **Expected result:** GAP. The source has no restore action for archived assets (Delete sets the asset inactive; no controller restores it). Record "Gap confirmed" if no restore exists. If a restore exists, test it and record the result.
- **Why it matters:** The brief asks for soft delete or restore. A missing restore means an archived asset cannot be recovered from the UI.
- **Cleanup:** None.

---

## I. Multi-step lifecycle routes

### NP-053: Assigned, transferred, repaired, returned damaged, disposed
- **Roles:** Asset Manager, Department Head, transfer approver, disposal approver.
- **Preconditions and data:** Asset `TMP-NP-053 laptop` In Store.
- **Steps:**
  1. Assign the asset permanently to Staff in Department A.
  2. Transfer it to a user in Department B. Approve the transfer as the approver.
  3. As the Department Head, report a Damaged incident.
  4. Create a Corrective maintenance ticket.
  5. Complete the ticket with keep in store, condition Fair.
  6. Assign the asset to the Department B user again.
  7. Return it with Return Condition Damaged and notes `TMP-NP-053 hinge broken`.
  8. Submit a disposal request with Method Write-off and approve it as the approver.
  9. Open the custody history, movement history and Audit Trail.
- **Expected result:** Statuses in order: In Store, Assigned, (AwaitingApproval), Assigned in B, Damaged, UnderMaintenance, In Store, Assigned, Returned, (AwaitingApproval), Disposed. The histories show each step in order with the correct users.
- **Why it matters:** This is the full life of an asset. Each handoff must leave the correct status and trail.
- **Cleanup:** Log the disposed asset.

### NP-054: Purchase receipt, pool assignment, incident, claim, repair, reassign
- **Roles:** Procurement Officer, Asset Manager, Finance Officer.
- **Preconditions and data:** Approved requisition `TMP-NP-054 projector`, quantity 1.
- **Steps:**
  1. Record the PO and receive 1 unit to Store.
  2. Assign the new asset as Department pool to a department.
  3. Add an insurance policy.
  4. Report a Water damage incident.
  5. Create a linked claim.
  6. Create a Vendor repair ticket. Record whether this is allowed while the asset is Damaged.
  7. Complete the ticket with keep in store.
  8. As Finance, settle the claim.
  9. Assign the asset to a person.
- **Expected result:** Each step is recorded. Record the status after each step. At the end the asset is Assigned to the person, the claim is Settled and the incident is Closed.
- **Why it matters:** Pool assets also get damaged and insured, and must return to use.
- **Cleanup:** Return and archive the asset.

### NP-055: Temporary loan, transfer during the loan, late return with missing accessories
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-055 camera` In Store.
- **Steps:**
  1. Assign Temporary to Staff with expected return date 30 Dec 2026.
  2. Transfer it to another user. Approve if needed.
  3. Return it with Missing Accessories ticked, condition Fair, notes `TMP-NP-055 lens cap missing`.
  4. Open the custody history.
- **Expected result:** The transfer changes the custodian. The return is accepted from the new custodian and the asset is Returned. The history shows Assigned, Transferred, Returned, with the missing accessories note.
- **Why it matters:** Loans often change hands before they come back.
- **Cleanup:** Archive the asset.

### NP-056: Request, fulfil, return, reassign, retire tag
- **Roles:** Staff, Asset Manager, Company Admin.
- **Preconditions and data:** In Store asset `TMP-NP-056 headset`.
- **Steps:**
  1. As Staff, request the asset. As the Asset Manager, approve and fulfil it to Staff.
  2. Return it with condition Good.
  3. Assign it to another user.
  4. Return it again.
  5. As the Company Admin, retire it with a reason.
  6. Open Retired assets.
- **Expected result:** Statuses: In Store, Assigned, Returned, Assigned, Returned, Retired. The request shows Fulfilled. The asset is listed in Retired assets.
- **Why it matters:** An asset can serve several users before it is retired.
- **Cleanup:** Log the retired asset.

### NP-057: Damaged incident closed without repair returns the asset to store
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-057 monitor` assigned to Staff.
- **Steps:**
  1. Report a Misuse incident.
  2. Confirm the status Damaged.
  3. Set the incident to "Under review", then Closed.
  4. Open the asset.
  5. Assign it.
- **Expected result:** After Closed, the asset is In Store (the source sets In Store when a Damaged incident is closed). The custodian is recorded as it was, or cleared; record which. Step 5 succeeds if the asset is In Store with no custodian.
- **Why it matters:** A closed damage report must not leave the asset stuck in Damaged.
- **Cleanup:** Return and archive the asset.

### NP-058: Written off incident retires a damaged asset
- **Roles:** Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-058 printer` with a Fire damage incident and no active claim.
- **Steps:**
  1. Report the Fire damage incident. Confirm Damaged.
  2. Set the incident to "Written off".
  3. Open the asset.
  4. Try to edit the asset.
- **Expected result:** The asset is Retired. Record whether edit is allowed.
- **Why it matters:** Write-off must remove the asset from use.
- **Cleanup:** Log the asset.

### NP-059: Asset request rejected, requisition approved, receipt, assignment, transfer
- **Roles:** Staff, Asset Manager, Department Head, Procurement Officer, transfer approver.
- **Preconditions and data:** Category with no stock. `TMP-NP-059 laptop`.
- **Steps:**
  1. As Staff, submit an asset request. As the Asset Manager, reject it with a reason.
  2. As the Department Head, submit a requisition for `TMP-NP-059 laptop`.
  3. Approve it, record the PO, and receive 1 unit.
  4. Assign the new asset to Staff.
  5. Transfer it to another user and approve.
- **Expected result:** The rejected request stays Rejected. The new asset goes through In Store, Assigned, and Assigned to the new user. All records are linked in the histories.
- **Why it matters:** When a request is refused, the purchase route must still deliver the asset.
- **Cleanup:** Return and archive the asset.

### NP-060: Repair with "assign to user", then disposal rejected, then archive
- **Roles:** Asset Manager, disposal approver, Company Admin.
- **Preconditions and data:** Asset `TMP-NP-060 laptop` In Store.
- **Steps:**
  1. Create a maintenance ticket and complete it with assign to a user.
  2. Submit a disposal request and have it rejected.
  3. Confirm the asset is still Assigned.
  4. Return the asset.
  5. As the Company Admin, archive it.
- **Expected result:** After step 1 the asset is Assigned to the user. After step 2 it is still Assigned to the same user. After step 4 it is Returned. After step 5 it is archived.
- **Why it matters:** A rejected disposal must not change custody.
- **Cleanup:** None (archived).

### NP-061: Two-department chain of transfers with one rejection in the middle
- **Roles:** Asset Manager, transfer approver.
- **Preconditions and data:** Asset `TMP-NP-061 laptop` assigned in Department A.
- **Steps:**
  1. Transfer to a user in Department B and approve.
  2. Transfer to a user in Department C. Reject it.
  3. Confirm the asset is still in Department B with the B user.
  4. Transfer to a user in Department C again and approve.
  5. Open the movement history and filter Movement = Transfer.
- **Expected result:** The asset ends in Department C with the C user. The movement history shows two completed transfers. The rejected transfer is in the custody history or approval history.
- **Why it matters:** A chain of moves must keep the correct department at each step.
- **Cleanup:** Return and archive the asset.

---

## J. Role handoffs, permission denials, approval limits

### NP-062: Requisition for a person in company custody, receipt that assigns the person, then return, repair and transfer
- **Roles:** Department Head or Staff who can create requisitions, Procurement Officer, Asset Manager.
- **Preconditions and data:** Item `TMP-NP-062 laptop`, quantity 1. Target person `staff@asset.local` (or another active person).
- **Steps:**
  1. Open **Requisitions**, click **New requisition**.
  2. In "1. Where should the goods go?", choose **A person** and the target person.
  3. Under "Where should the asset be recorded?", choose "In company custody, held by <person>" if it is offered. If the person has no room, the form says the asset stays in company custody, held by them.
  4. Enter the item, quantity 1 and a justification `TMP-NP-062 for new starter`, and submit.
  5. Approve each stage as the configured approvers.
  6. As Procurement, click **Record purchase order** and save a PO for 1 unit.
  7. As `assetmanager@asset.local`, open **Receive goods**, keep Destination **Store (company custody)**, and click **Receive & create assets**.
  8. Open the new asset. Read Status, Current Custodian and Department.
  9. Return the asset with Return Condition `RepairNeeded`.
  10. Create an Internal repair ticket and complete it with keep in store.
  11. Assign the asset to another person, then transfer it to a third person. Approve if needed.
  12. Open the custody history.
- **Expected result:** After step 7 the new asset is Assigned to the target person, with the handover note "Company custody, held by the requisition's person target ...". If the destination was a department, record the result instead. The asset then goes Returned, UnderMaintenance, In Store, Assigned, and Assigned to the third person. The custody history shows each step.
- **Why it matters:** Goods bought for a person should reach that person without a separate assignment, and then follow the normal lifecycle.
- **Cleanup:** Return the asset and archive it. Log the requisition and PO numbers.

### NP-063: Auditor can read the lifecycle trail but cannot change it
- **Roles:** Auditor, Asset Manager.
- **Preconditions and data:** Asset `TMP-NP-063 laptop` with an assignment and a return.
- **Steps:**
  1. As `auditor@asset.local`, open the asset and its tabs: Assignment / Custody History, Movement history, Audit Trail.
  2. Open **Audit Logs** and **Movements**.
  3. Look for **Assign**, **Return**, **Transfer**, **Edit** and **Delete**.
  4. Open the Assign URL directly.
- **Expected result:** The Auditor sees the history. No change actions are shown. The direct URL shows Forbidden.
- **Why it matters:** Audit must be read only.
- **Cleanup:** Archive the asset as Company Admin.

### NP-064: Finance Officer can approve requisitions and edit claims, but cannot assign
- **Roles:** Finance Officer.
- **Preconditions and data:** A pending requisition whose current stage is Finance Officer, if such a path exists. A claim. Asset `TMP-NP-064 laptop`.
- **Steps:**
  1. As `finance@asset.local`, open **Pending Approvals**.
  2. If a requisition waits for Finance, approve it.
  3. Open a claim and update its status.
  4. Try to open Assign for the asset.
- **Expected result:** Finance can act on its approval stage and on claims. Assign is not available and the direct URL shows Forbidden. If no path uses Finance, record that for step 2.
- **Why it matters:** Finance has money duties, not custody duties.
- **Cleanup:** Archive the asset.

### NP-065 (GAP): Approval limits by amount
- **Roles:** Company Admin.
- **Preconditions and data:** None.
- **Steps:**
  1. Open **Settings**, **Approval Matrix**.
  2. Look for an amount threshold or limit for requisition, transfer or disposal stages.
  3. Open a requisition and a purchase order and look for amount-based routing.
- **Expected result:** GAP. The source has no amount-based approval limit. Approval stages are by role only. Record "Gap confirmed" if no limit exists.
- **Why it matters:** The brief asks for approval limits. Without them, a large purchase follows the same path as a small one.
- **Cleanup:** None.

### NP-066 (GAP): Physical audit or verification (stock-take)
- **Roles:** Auditor, Asset Manager.
- **Preconditions and data:** None.
- **Steps:**
  1. Look in the sidebar and in **Reports** for a verification, stock-take or audit session screen.
  2. Open **Scan** lookup and scan or type a `TMP-` tag.
- **Expected result:** GAP. The source has no verification or stock-take workflow. Scan lookup only finds an asset and shows its status. Record "Gap confirmed" if none exists.
- **Why it matters:** The brief asks for audit or verification. Today the Auditor can only read logs and reports.
- **Cleanup:** None.

### NP-067: Role handoff through notifications
- **Roles:** Asset Manager, transfer approver.
- **Preconditions and data:** Assigned asset `TMP-NP-067 laptop`. Transfer approval enabled.
- **Steps:**
  1. As the Asset Manager, submit a transfer.
  2. As the approver, open **Notifications** and click **Unread**.
  3. Click **Open** on the transfer notification.
  4. Approve the transfer.
  5. As the Asset Manager, open **Notifications**.
- **Expected result:** The approver gets a notification that opens the asset with the pending transfer. After approval, the requester gets "Transfer approved". Mark as read works.
- **Why it matters:** Handoffs depend on the next role seeing the work.
- **Cleanup:** Return and archive the asset.

---

## K. Two tenants at the same time (nanosoft and nis)

### NP-068: Same lifecycle steps in both tenants at the same time
- **Roles:** `assetmanager@asset.local`, `nis.assetmanager@asset.local`.
- **Preconditions and data:** `TMP-NP-068 ns laptop` in nanosoft and `TMP-NP-068 nis laptop` in nis, both In Store.
- **Steps:**
  1. In context A, sign in to `/nanosoft/`. In context B, sign in to `/nis/`.
  2. At the same time, assign each asset to a staff user of the same tenant.
  3. At the same time, return both assets.
  4. Search each tenant's Assets for `TMP-NP-068`.
- **Expected result:** Each asset follows its own steps. Nanosoft search shows only the ns asset. NIS search shows only the nis asset.
- **Why it matters:** Tenants work at the same time and must not affect each other.
- **Cleanup:** Archive both assets in their own tenant.

### NP-069: Create similar copies, batch assign them to people and a pool, then return, repair and transfer
- **Roles:** Asset Manager, Department Head.
- **Preconditions and data:** Source asset `TMP-NP-069 chair` In Store, with a category, type and sub-type. Three copies with serials `TMP-NP-069-S1`, `TMP-NP-069-S2`, `TMP-NP-069-S3`.
- **Steps:**
  1. As `assetmanager@asset.local`, open the source asset and click **Create similar**.
  2. Add three rows. Give each row its own room or department and its serial. Save.
  3. On "Similar assets created", note the three new tags. Confirm each copy is In Store and has its own tag.
  4. From the Assets list, select the three copies and open **Assign Assets** (batch assign).
  5. Set copy 1 and copy 2 to two different people. Leave copy 3 without a custodian, with a department or room chosen in "Assignment defaults" so it becomes a department pool. Click **Save assignments**.
  6. Read "Batch assignment completed: X assigned, Y skipped."
  7. Open copy 3. Confirm it is Assigned with no custodian.
  8. Return copy 1 with Return Condition `Damaged`.
  9. Create a Corrective maintenance ticket for copy 1 and complete it with keep in store.
  10. Assign copy 1 again to a person.
  11. As `departmenthead@asset.local` (or the Asset Manager), transfer copy 2 to another person in the same department. Approve it if approval is on.
  12. Open **Movements** and filter by the three tags.
- **Expected result:** Three copies exist, each with its own tag and serial, and the source asset is unchanged. Step 6 shows "3 assigned, 0 skipped". Copy 1 goes Returned, UnderMaintenance, In Store, Assigned. Copy 2 ends Assigned to the new person. Copy 3 stays a department pool. The movement history shows the assignments, the return and the transfer.
- **Why it matters:** Bulk registration and bulk assignment are used for furniture and classroom stock. Each copy must keep its own lifecycle after the batch.
- **Cleanup:** Return copies 1 and 2, and return copy 3 from the pool. Archive the three copies and the source asset.

### NP-070: Pending approvals do not cross tenants
- **Roles:** `procurement@asset.local`, `nis.procurement@asset.local`, Department Heads of both tenants.
- **Preconditions and data:** `TMP-NP-070 ns item` requisition in nanosoft and `TMP-NP-070 nis item` requisition in nis, both pending.
- **Steps:**
  1. Submit both requisitions at about the same time.
  2. As each Procurement Officer, open **Pending Approvals**.
  3. Search each Requisitions list for `TMP-NP-070`.
- **Expected result:** Each approver sees only the requisition of their own tenant.
- **Why it matters:** An approver must not approve another tenant's purchase.
- **Cleanup:** Reject both requisitions with notes `TMP-` cleanup, or leave and log them.

### NP-071: Approval Matrix change in one tenant does not change the other
- **Roles:** `nanosoft@asset.local`, `nis@asset.local`.
- **Preconditions and data:** Note the nis Requisition settings first.
- **Steps:**
  1. As the nanosoft Company Admin, note the Requisition approval settings.
  2. As the nis Company Admin, open **Settings**, **Approval Matrix**, and read the nis settings.
  3. As the nanosoft Company Admin, change a Requisition stage role and save.
  4. As the nis Company Admin, reload the Approval Matrix.
  5. Restore the nanosoft settings.
- **Expected result:** The nis settings do not change. The nanosoft settings are restored.
- **Why it matters:** Settings are per tenant.
- **Cleanup:** Confirm both matrices are as before.

### NP-072: Same asset tag or serial in both tenants
- **Roles:** Both Asset Managers.
- **Preconditions and data:** Serial `TMP-NP-072-S1`.
- **Steps:**
  1. In nanosoft, create `TMP-NP-072 ns` with serial `TMP-NP-072-S1`.
  2. In nis, create `TMP-NP-072 nis` with the same serial.
  3. Record the tags given to both assets.
  4. In each tenant, use Scan lookup with the serial.
- **Expected result:** The nis create is accepted (serial uniqueness is per tenant). Each scan finds only the asset of its own tenant. Record the tags.
- **Why it matters:** Tenants can use the same serial numbers and tag patterns.
- **Cleanup:** Archive both assets.

### NP-073: Concurrent edits of the same asset by two users in one tenant
- **Roles:** `assetmanager@asset.local`, `nanosoft@asset.local`.
- **Preconditions and data:** Asset `TMP-NP-073 laptop`.
- **Steps:**
  1. In context A, open **Edit** for the asset.
  2. In context B, open **Edit** for the same asset.
  3. In A, change Description to `TMP-NP-073 edit A` and save.
  4. In B, change Description to `TMP-NP-073 edit B` and save without reloading.
  5. Open the asset and the Audit Trail.
- **Expected result:** Record the result. Either B is refused with "The record was modified by another user. Refresh and try again.", or B saves and overwrites A. The Audit Trail shows the saves. A silent overwrite is a finding.
- **Why it matters:** Lost updates hide changes.
- **Cleanup:** Archive the asset.

### NP-074: Incident without a photo, photo added later, repair, insurance claim, then disposal
- **Roles:** Staff, Asset Manager, Finance Officer, disposal approver.
- **Preconditions and data:** Asset `TMP-NP-074 laptop` assigned to `staff@asset.local`, with an insurance policy `TMP-NP-074-POL`. A small JPG or PNG file for the damage photo (under 10 MB).
- **Steps:**
  1. As Staff, open **My Assets**, click **Report issue** on the asset, choose Accident, severity High, enter `TMP-NP-074 dropped on stairs`, leave the photo empty, and click **Submit Incident**.
  2. Confirm the message "Incident reported. Upload a damage photo from the asset Documents tab."
  3. As `assetmanager@asset.local`, open the asset. Confirm the status Damaged. Open the **Documents** tab and find the row with status "Pending upload".
  4. Click **Upload photo** on that row and upload the photo. Confirm "Process-linked photo uploaded successfully." or "Damage photo uploaded and linked to the incident."
  5. Return the asset if it is still Assigned (record whether Return is allowed while the asset is Damaged).
  6. Create a Vendor repair ticket. Record whether a ticket can be opened while the asset is Damaged.
  7. If the ticket was created, complete it with keep in store and condition Fair.
  8. Open **Insurance / Claims**, click **Initiate claim**, link the incident, and click **Create Claim**.
  9. As `finance@asset.local`, set the claim to Approved, then to Settled with an approved amount.
  10. Open the incident and the asset. Record their statuses.
  11. If the asset is not fit for use, open the **Disposal** tab, submit a disposal request with Method Write-off, and have the disposal approver (not the requester) click **Approve disposal**.
  12. Open the custody history and the Audit Trail.
- **Expected result:** The incident is saved without a photo, and the Documents tab shows the pending photo until step 4. The photo is then linked to the incident. The claim is Settled, and the linked incident is Closed. Record the asset status after each step, because the repair, the claim settlement and the incident closure can each change it. If step 11 is done, the asset is Disposed. The histories show the incident, the photo, the repair, the claim and the disposal in order.
- **Why it matters:** Damage is often reported by the user before a photo is available. The photo, repair, insurance and disposal steps must stay linked to the same incident.
- **Cleanup:** If the asset is not disposed, archive it. Log the incident and claim numbers.

### NP-075: Damaged label replaced from spare tags, old tag still finds the asset, then assignment, transfer and return
- **Roles:** Asset Manager (needs `Assets.Edit`), transfer approver.
- **Preconditions and data:** Asset `TMP-NP-075 laptop` In Store. At least one free tag in the Spare Tags room. If there is no spare tag, record BLOCKED. Note the current tag.
- **Steps:**
  1. As `assetmanager@asset.local`, open the asset and click **Replace tag**.
  2. Under "Free tags in Spare Tags", pick a spare tag. Type the current tag to confirm the asset. Choose the reason "Tag damaged or unreadable" and continue.
  3. On "Confirm replace tag", check Current tag, New tag and Reason. Read "The old tag stays as an alias of this asset. The spare record is archived, not deleted. Nothing is printed." Click **Confirm**.
  4. Confirm "Tag replaced. The old tag still finds this asset."
  5. Open **Scan** lookup (or global search) and enter the old tag. Then enter the new tag.
  6. Assign the asset permanently to a staff user.
  7. Transfer it to another person. Approve if approval is on.
  8. Return it with Return Condition Good.
  9. Search again with the old tag.
  10. Open the asset's label preview only. Do not click **Print to Zebra** or **Print label**.
- **Expected result:** The asset has the new tag. Both the old tag and the new tag find the same asset in step 5 and step 9. The asset goes Assigned, Assigned to the new person, Returned. The label preview shows the new tag. Nothing is printed.
- **Why it matters:** Labels get damaged in use. Replacing a tag must not break later custody steps or searches by the old tag.
- **Cleanup:** Archive the asset. Log the old and new tags.

