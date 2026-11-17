# New assets use their own room's code

Status: implemented on `feature/room-code-tags` using the PM's recommended answers **Q1 C** and **Q2 (i)**. Allan has not confirmed these answers yet. The fallback, the rename-tool save, the backfill, and the Music Room / proposed-CSV scripts are isolated so A, B, or (ii) can be swapped later without rewriting the add paths.

This is separate from the already-shipped Scan/Lookup "keep the looked-up code" work, and from `feature/room-code-required` (tag initials required when creating a room).

## The problem

No room had its tag code saved on `Department.AssetTagPrefix`. The 21 Oct rename tool changed Art room's assets to ENT-ART-001..060 but never stored ENT-ART on the room. New assets therefore walked the existing resolver and derived a fresh prefix from department + room names (Art room gave ACADEM-ARTROO-001 instead of ENT-ART-061). Music Room has no stored code and no rename history; its 157 assets still have old random 10-character tags.

The bug is about which *prefix* the TARGET room uses. Create similar already passed the row's room into `Create`. Import already called `AssetTagPrefixGenerator.TryGenerate` with the row's `DepartmentId`. Receiving already created assets through `AssetService.CreateReceived` with the destination room and `AssetTag = null`.

## Q1 — How a new asset finds its room's code

- **A.** Data only. Save codes on rooms through the Tag initials screen (or an approved data script). No runtime guess from rename history.
- **B.** Code only. If a room has no saved code, use the code from that room's last applied tag rename. No data change; guesswork when a batch used mixed prefixes.
- **C. (implemented, recommended)** Both. From now on the rename tool saves the prefix it used onto a room that has none, when the prefix is unique in the company (cece3b3 / `AssetTagInitialsRules`). The B lookup stays as a fallback. A one-time script (staged, not run) can fill codes from past rename batches.

### Precedence (resolver)

1. The asset's own node's stored `AssetTagPrefix` (a stored room code beats rename history).
2. If that node is a room or class with no stored code, and the history fallback is on, the prefix from that room's latest applied (not undone) rename batch. This beats a parent override, section, tenant, or derived prefix, so Art room becomes ENT-ART, not ACADEM or ACADEM-ARTROO.
3. A stored override on a parent (nearest first).
4. Section prefix (existing).
5. Tenant default prefix (existing).
6. Derived department + room prefix (existing fallback). A room with no stored code and no history keeps this path — for example ACADEM-ARTROO.

History is omitted when the latest batch for that room used more than one prefix. The room is taken from the asset's *current* `DepartmentId` (the batch tables do not store the historical room).

### Adjusting later

| If Allan picks | What to change |
| --- | --- |
| **A** | Set tenant setting `AssetTag.Prefix.UseRenameHistoryFallback=false` (or leave the lookup unpopulated). Keep or drop `AssetTag.Rename.SaveRoomPrefix` as he prefers; codes then come only from Tag initials / approved data scripts. Do not rely on the runtime guess. |
| **B** | Leave the history fallback on. Set `AssetTag.Rename.SaveRoomPrefix=false`. Do not run the backfill or Music Room / CSV scripts. |
| **C** (current) | Both settings stay at their default (true). Run the backfill script only with explicit approval. |
| **Q2 (i)** (current) | Apply the Music Room script (org 13, room 268 = ENT-MUSIC) when approved; optionally the full proposed-CSV script. |
| **Q2 (ii)** | Do not apply the Music Room or proposed-CSV scripts. Rooms with no stored code and no history keep the existing derived / section / tenant fallback (they do *not* switch to random 10-character tags unless structured prefixes are turned off for the company). |

Seams (do not scatter this logic into each add path):

- `AssetTagRenameHistoryFallback` and `AssetTagPrefixResolver.Options.UseRenameHistoryFallback` / `RenameHistoryPrefixes`
- `AssetTagRenameRoomPrefixSaver` (called from `SettingsController.AssetTagRenameApply`)
- Staged console scripts under `database/scripts/ops/LiveDB_Update_20261116_RoomCodeTags/` (not run)

## Q2 — Music Room and other rooms with no code

- **(i) (implemented, recommended)** Music Room gets a code. Staged script (not run) sets Test-WF (local org 13) Music Room id 268 to `ENT-MUSIC` from `proposed_room_codes_20261113.csv`. An optional second script applies the full proposed CSV (still not run).
- **(ii)** Leave those rooms without a stored code. New assets then follow the resolver fallback above, not a new "always random" mode.

## Editing a stored room or class code

Users with `Departments.EditRoomCode` (its own right on the Roles page, assignable to any role; not `Departments.Edit` and not `Settings.Manage`) can change Tag initials (`Department.AssetTagPrefix`) on that screen. The field is read-only without the right. `SaveTagInitials` also checks this right, so the server enforces it and not only the UI. Users without the right cannot change the code. The room or department Edit screen itself still requires `Departments.Edit`.

Saving a changed code never retags existing assets and does not touch existing `AssetTag` values, rename-batch history, or the old prefix's `AssetTagSequence` row. Only tags generated after the save use the new code. Numbering for the new code is `max(counter for the new prefix, highest used NNN for the new prefix in the company) + 1`. A room or class code can be changed but not cleared; departments and sub-departments can still clear back to inherit. Codes stay unique per company among active units (case-insensitive, trimmed). Once a room has a stored code, that stored code beats rename-history fallback.

The Edit screen shows a short note that changing the code only affects new tags and existing tags keep their current code. The change is audited as `Departments.TagInitialsChanged`.
## Numbering

Unchanged rule, now honoured once the prefix is the room's code:

`next = max(AssetTagSequence counter for that prefix, highest used NNN for that prefix in the company) + 1`

At least 3 digits, never reused. Example: Art room 251 with 60 ENT-ART tags gives ENT-ART-061. Import uses the same `AssetTagPrefixGenerator` as Create and Receive (already shared; this work wires the history map into that helper).

## Scripts (staged only, not run)

Follow `live-db-console-script-run`: `01_backup` (COPY_ONLY, RESULT BACKUP_OK), `01b_backup_check`, `02_precheck` (READY / ALREADY_APPLIED / FAIL), `03_change` (one transaction, fresh COPY_ONLY backup guard, RESULT `*_OK`), `04_verify` (ALL_PASS). Idempotent. No `GO`. No `'<'` + letter, no `&#`.

1. `Backfill_FromRenameBatches` — generic for any company. Fills empty room/class `AssetTagPrefix` from the latest applied rename batch (Test-WF batches 3 and 4 are the motivating case, not a hard filter). Unique per company; mixed-prefix rooms and clashes are skipped.
2. `MusicRoom_268_ENT-MUSIC` — Test-WF local, org 13, Music Room 268 = ENT-MUSIC.
3. `Optional_ProposedCsvCodes` — applies proposed codes from the 13 Nov CSV where the room exists, is active, still has no code, and the code is unique.

Rollback for each is: stop the site and restore the COPY_ONLY backup from `01_backup`. That undoes everything done after the backup.

## Out of scope

- No push, no PR, no :8080 publish, nothing on live, no printing.
- Do not run any of these scripts until Allan explicitly approves that exact change.
- `feature/room-code-required` refs are not touched.
