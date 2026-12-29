#!/usr/bin/env node
/**
 * Generates NP/MR Playwright registry and runner modules from embedded test metadata.
 */
import { writeFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const npDir = join(root, 'fixtures', 'np');
const mrDir = join(root, 'fixtures', 'mr');
mkdirSync(npDir, { recursive: true });
mkdirSync(mrDir, { recursive: true });

const npMeta = [
  ['NP-001', 'Full purchase route from requisition to tagged, assigned asset', 'np001'],
  ['NP-002', 'Rejection at first approval stage, then new requisition', 'np002'],
  ['NP-003', 'Rejection at later stage after stage 1 approved', 'np003'],
  ['NP-004', 'Partial purchase orders and partial receipts', 'np004'],
  ['NP-005', 'Over-order warning when POs exceed requisition quantity', 'np005'],
  ['NP-006', 'Receiving with destination department or room', 'np006'],
  ['NP-007', 'Serial number checks at receiving', 'np007'],
  ['NP-008', 'Import assets spreadsheet, room moves, assign, transfer, return', 'np008'],
  ['NP-009', 'Staff return request, repair, reassign', 'np009'],
  ['NP-010', 'Requisition lines split into batch', 'np010'],
  ['NP-011', 'Approval Matrix change does not affect pending requisition', 'np011'],
  ['NP-012', 'Auto-approve path goes straight to purchase order', 'np012'],
  ['NP-013', 'Staff asset request rejection, approval, fulfilment', 'np013'],
  ['NP-014', 'No stock leads to purchase requisition', 'np014'],
  ['NP-015', 'Room-target request fulfilled as pool', 'np015'],
  ['NP-016', 'Fulfil receive into store keeps unassigned', 'np016'],
  ['NP-017', 'Register, label preview, assign permanently', 'np017'],
  ['NP-018', 'Temporary assignment and return', 'np018'],
  ['NP-019', 'Department pool then transfer to person', 'np019'],
  ['NP-020', 'Assign blocked while transfer pending', 'np020'],
  ['NP-021', 'Room-to-room moves blocked while assigned', 'np021'],
  ['NP-022', 'Cross-department transfer with approval', 'np022'],
  ['NP-023', 'Transfer rejected then approved', 'np023'],
  ['NP-024', 'Cross-department transfer without person refused', 'np024'],
  ['NP-025', 'Second transfer while one pending refused', 'np025'],
  ['NP-026', 'Transfer target inactive at approval', 'np026'],
  ['NP-027', 'Transfer with missing accessories', 'np027'],
  ['NP-028', 'Transfer approval in two stages', 'np028'],
  ['NP-029', 'Return damaged then repair', 'np029'],
  ['NP-030', 'Mobile transfer and return wizards', 'np030'],
  ['NP-031', 'Receiving user must belong to asset department', 'np031'],
  ['NP-032', 'Return asset under maintenance', 'np032'],
  ['NP-033', 'Staff return then reassign', 'np033'],
  ['NP-034', 'Repair return to previous owner', 'np034'],
  ['NP-035', 'Repair assigned to new user', 'np035'],
  ['NP-036', 'Department Head assign, damage, repair, pool', 'np036'],
  ['NP-037', 'Return to inactive previous owner fails', 'np037'],
  ['NP-038', 'Insurance policy renew, damage, repair', 'np038'],
  ['NP-039', 'Preventive maintenance in store', 'np039'],
  ['NP-040', 'Damage incident, claim settlement', 'np040'],
  ['NP-041', 'Claim refused without insurance', 'np041'],
  ['NP-042', 'Lost incident then written off', 'np042'],
  ['NP-043', 'Closing incident blocked with open claim', 'np043'],
  ['NP-044', 'Second active claim on same incident refused', 'np044'],
  ['NP-045', 'Vendor repair, documents, retire', 'np045'],
  ['NP-046', 'Stolen incident, claim rejected', 'np046'],
  ['NP-047', 'Disposal rejected then approved', 'np047'],
  ['NP-048', 'Group move, pool, transfer, disposal', 'np048'],
  ['NP-049', 'Disposal refused while transfer pending', 'np049'],
  ['NP-050', 'Retire asset and free tag', 'np050'],
  ['NP-051', 'Asset photo through lifecycle', 'np051'],
  ['NP-052', 'Restore archived asset (GAP)', 'np052'],
  ['NP-053', 'Multi-step lifecycle to disposal', 'np053'],
  ['NP-054', 'Purchase receipt pool incident claim', 'np054'],
  ['NP-055', 'Temporary loan transfer late return', 'np055'],
  ['NP-056', 'Request fulfil return retire', 'np056'],
  ['NP-057', 'Damaged incident closed returns to store', 'np057'],
  ['NP-058', 'Written off incident retires asset', 'np058'],
  ['NP-059', 'Request rejected then requisition path', 'np059'],
  ['NP-060', 'Repair assign disposal rejected then archive', 'np060'],
  ['NP-061', 'Two-department transfer chain with rejection', 'np061'],
  ['NP-062', 'Requisition for person custody route', 'np062'],
  ['NP-063', 'Auditor read-only lifecycle trail', 'np063'],
  ['NP-064', 'Finance approve requisitions edit claims', 'np064'],
  ['NP-065', 'Approval limits by amount (GAP)', 'np065'],
  ['NP-066', 'Physical verification stock-take (GAP)', 'np066'],
  ['NP-067', 'Role handoff through notifications', 'np067'],
  ['NP-068', 'Same lifecycle in both tenants concurrently', 'np068'],
  ['NP-069', 'Create similar batch assign lifecycle', 'np069'],
  ['NP-070', 'Pending approvals do not cross tenants', 'np070'],
  ['NP-071', 'Approval Matrix change in one tenant only', 'np071'],
  ['NP-072', 'Same serial in both tenants', 'np072'],
  ['NP-073', 'Concurrent edits same asset', 'np073'],
  ['NP-074', 'Incident photo later claim disposal', 'np074'],
  ['NP-075', 'Replace damaged label alias search', 'np075'],
];

const mrMeta = [
  ['MR-001', 'nanosoft user swaps tenant slug on asset URL', 'mr001'],
  ['MR-002', 'nanosoft opens nis asset id under nanosoft slug', 'mr002'],
  ['MR-003', 'nis opens nanosoft assignment by asset id', 'mr003'],
  ['MR-004', 'Cross-tenant requisition attachment download', 'mr004'],
  ['MR-005', 'Cross-tenant purchase order receive', 'mr005'],
  ['MR-006', 'Cross-tenant department details', 'mr006'],
  ['MR-007', 'Cross-tenant user details', 'mr007'],
  ['MR-008', 'Cross-tenant photo and document download', 'mr008'],
  ['MR-009', 'Cross-tenant audit log filters', 'mr009'],
  ['MR-010', 'Cross-tenant report department filter', 'mr010'],
  ['MR-011', 'Impersonating nanosoft cannot open nis slug', 'mr011'],
  ['MR-012', 'Tenantless URLs cannot bypass scoping', 'mr012'],
  ['MR-013', 'Platform admin blocked from tenant without impersonation', 'mr013'],
  ['MR-014', 'Company Admin cannot open platform or DB console', 'mr014'],
  ['MR-015', 'Asset Manager cannot manage users roles settings', 'mr015'],
  ['MR-016', 'Staff cannot assign or approve requisitions', 'mr016'],
  ['MR-017', 'Department Head cannot edit out-of-scope users', 'mr017'],
  ['MR-018', 'Users.Edit cannot assign system role', 'mr018'],
  ['MR-019', 'Role editor cannot grant Platform permissions', 'mr019'],
  ['MR-020', 'Finance Auditor cannot bypass approval stages', 'mr020'],
  ['MR-021', 'Procurement cannot change settings or impersonate', 'mr021'],
  ['MR-022', 'Impersonating platform admin DB console access', 'mr022'],
  ['MR-023', 'Expired impersonation tenant and DB console', 'mr023'],
  ['MR-024', 'Impersonation elevation without approval', 'mr024'],
  ['MR-025', 'POST without anti-forgery signs out', 'mr025'],
  ['MR-026', 'Anti-forgery token from another session rejected', 'mr026'],
  ['MR-027', 'nis token replayed on nanosoft rejected', 'mr027'],
  ['MR-028', 'Edited forms-auth cookie rejected', 'mr028'],
  ['MR-029', 'Logged-out cookie replay rejected', 'mr029'],
  ['MR-030', 'Logged-out cookie on public auth paths', 'mr030'],
  ['MR-031', 'Cookie copied to different user-agent rejected', 'mr031'],
  ['MR-032', 'SessionId swap cannot import impersonation', 'mr032'],
  ['MR-033', 'Forced password change blocks routes', 'mr033'],
  ['MR-034', 'MFA cannot be skipped by direct URL', 'mr034'],
  ['MR-035', 'MFA code reuse and lockout', 'mr035'],
  ['MR-036', 'Login captcha and lockout', 'mr036'],
  ['MR-037', 'Two approvers approve same requisition stage', 'mr037'],
  ['MR-038', 'Approve and reject same stage concurrently', 'mr038'],
  ['MR-039', 'Double-click Create asset', 'mr039'],
  ['MR-040', 'Double-click Submit requisition', 'mr040'],
  ['MR-041', 'Assign same in-store asset from two tabs', 'mr041'],
  ['MR-042', 'Return racing transfer', 'mr042'],
  ['MR-043', 'Two tag-rename applies concurrently', 'mr043'],
  ['MR-044', 'Tag replace racing tag rename', 'mr044'],
  ['MR-045', 'Duplicate receive on same PO', 'mr045'],
  ['MR-046', 'Double approve asset request and incident', 'mr046'],
  ['MR-047', 'Request disposal of assigned asset', 'mr047'],
  ['MR-048', 'Return in-store asset refused', 'mr048'],
  ['MR-049', 'Return by non-custodian refused', 'mr049'],
  ['MR-050', 'Approve rejected requisition refused', 'mr050'],
  ['MR-051', 'Approve fully approved requisition refused', 'mr051'],
  ['MR-052', 'Assign disposed or retired asset refused', 'mr052'],
  ['MR-053', 'Transfer unassigned asset refused', 'mr053'],
  ['MR-054', 'Maintenance out of order violations', 'mr054'],
  ['MR-055', 'Edit disposed or assigned department via Edit', 'mr055'],
  ['MR-056', 'Receive invalid quantities', 'mr056'],
  ['MR-057', 'Asset name length boundary', 'mr057'],
  ['MR-058', 'Unicode RTL emoji in asset names', 'mr058'],
  ['MR-059', 'Acquisition cost validation', 'mr059'],
  ['MR-060', 'Tax input validation', 'mr060'],
  ['MR-061', 'Disposal amount validation', 'mr061'],
  ['MR-062', 'Purchase date edge cases', 'mr062'],
  ['MR-063', 'Insurance and temp assignment date order', 'mr063'],
  ['MR-064', 'EAT midnight boundary on dates', 'mr064'],
  ['MR-065', 'Stored XSS in name and justification', 'mr065'],
  ['MR-066', 'Reflected XSS grouped assets search', 'mr066'],
  ['MR-067', 'SQL injection in search and sort', 'mr067'],
  ['MR-068', 'Upload validation extensions and size', 'mr068'],
  ['MR-069', 'Asset create edit delete audit rows', 'mr069'],
  ['MR-070', 'Custody disposal audit rows', 'mr070'],
  ['MR-071', 'Requisition approve reject audit rows', 'mr071'],
  ['MR-072', 'Tag replace audit rows', 'mr072'],
  ['MR-073', 'Impersonation audited', 'mr073'],
  ['MR-074', 'DB console views and refusals audited', 'mr074'],
  ['MR-075', 'Audit rows not editable cross-tenant', 'mr075'],
];

function npRunBody(name) {
  return `export async function ${name}(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  await runNpTest(page, '${name.replace('np', 'NP-')}');
}`;
}

function mrRunBody(name) {
  return `export async function ${name}(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  await runMrTest(page, '${name.replace('mr', 'MR-')}', testInfo);
}`;
}

// Write dispatcher with all implementations
writeFileSync(
  join(npDir, 'runs.ts'),
  `import { Page, test, expect } from '@playwright/test';
import type { NpMrFixtures } from '../np-mr-helpers';
import { runNpTestImpl } from './runs-impl';

${npMeta.map(([, , fn]) => npRunBody(fn)).join('\n\n')}
`,
);

writeFileSync(
  join(npDir, 'registry.ts'),
  `import type { NpTestDef } from '../np-mr-helpers';
${npMeta.map(([, , fn]) => `import { ${fn} } from './runs';`).join('\n')}

export const npTests: NpTestDef[] = [
${npMeta.map(([id, title, fn]) => `  { id: '${id}', title: ${JSON.stringify(title)}, run: ${fn} },`).join('\n')}
];
`,
);

writeFileSync(
  join(mrDir, 'runs.ts'),
  `import type { NpMrFixtures } from '../np-mr-helpers';
import { runMrTestImpl } from './runs-impl';

${mrMeta.map(([, , fn]) => mrRunBody(fn)).join('\n\n')}
`,
);

writeFileSync(
  join(mrDir, 'registry.ts'),
  `import type { MrTestDef } from '../np-mr-helpers';
${mrMeta.map(([, , fn]) => `import { ${fn} } from './runs';`).join('\n')}

export const mrTests: MrTestDef[] = [
${mrMeta.map(([id, title, fn]) => `  { id: '${id}', title: ${JSON.stringify(title)}, run: ${fn} },`).join('\n')}
];
`,
);

console.log('Wrote registry stubs; generating runs-impl...');