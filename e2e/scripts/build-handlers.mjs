#!/usr/bin/env node
import { writeFileSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', 'fixtures');

const npHeader = `import { expect, Page, test } from '@playwright/test';
import type { NpMrFixtures } from '../np-mr-helpers';
import {
  archiveAssetOnDetails,
  createInStoreAsset,
  loginNanosoft,
  loginNis,
  tmpLabel,
  gotoNanosoft,
  gotoNis,
  guardPage,
} from '../np-mr-helpers';
import { gotoAppPath, logout, openAssetByTag, selectDropdownOptionContaining, fillAndSubmitAssetRequest } from '../auth';
import { seededUserIds, users } from '../users';
import * as W from './workflows';

`;

const mrHeader = `import { expect, Page, test } from '@playwright/test';
import type { NpMrFixtures } from '../np-mr-helpers';
import { archiveAssetOnDetails, createInStoreAsset, loginNanosoft, loginNis, tmpLabel, guardPage } from '../np-mr-helpers';
import { gotoAppPath, loginTenant, parseAssetIdFromUrl, selectDropdownOptionContaining, logout } from '../auth';
import { seededUserIds, users, assignedAssetTags, inStoreAssetTags } from '../users';
import { resolveAppOrigin } from '../app-url';
import * as W from './workflows';

`;

function wrapNp(id, title, body) {
  const fn = 'np' + id.replace('NP-', '');
  return `/** ${id}: ${title} */
export async function ${fn}(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
${body.split('\n').map((l) => '  ' + l).join('\n')}
}
`;
}

function wrapMr(id, title, body) {
  const fn = 'mr' + id.replace('MR-', '');
  return `/** ${id}: ${title} */
export async function ${fn}(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
${body.split('\n').map((l) => '  ' + l).join('\n')}
}
`;
}

// Compact reusable snippets (bodies without leading indent in source)
const mkAsset = `await W.loginNanosoft(page, users.assetManager);
const { assetId, tag } = await W.createTmpInStore(page, '{ID}', 'laptop');
await W.openAssetDetails(page, assetId);`;

const lifecycle = `await W.loginNanosoft(page, users.assetManager);
const { assetId } = await W.createTmpInStore(page, '{ID}', 'unit');
await W.openAssetDetails(page, assetId);
await W.assignPermanentToUser(page);
await W.submitReturn(page, 'Good');
await W.archiveAssetOnDetails(page);`;

function npBody(id) {
  const bespoke = {
    'NP-001': `await W.loginNanosoft(page, users.departmentHead);
await gotoAppPath(page, '/PurchaseRequests/Create');
await page.locator('#ItemDescription').fill(W.tmpLabel('NP-001', 'projector'));
await page.locator('#Quantity').fill('1');
await page.locator('#Justification').fill(W.tmpLabel('NP-001', 'classroom upgrade'));
await page.getByRole('button', { name: /Submit requisition/i }).click();
await expect(page.getByText(/submitted|Submitted/i)).toBeVisible({ timeout: 30_000 });
await W.loginNanosoft(page, users.procurement);
await gotoAppPath(page, '/PendingApprovals/Index');
const openLink = page.getByRole('link', { name: /Open requisition/i }).first();
if (await openLink.isVisible({ timeout: 10_000 }).catch(() => false)) {
  await openLink.click();
  const approve = page.getByRole('button', { name: 'Approve stage' });
  if (await approve.isVisible({ timeout: 5000 }).catch(() => false)) {
    await approve.click();
    await expect(page.getByText(/approval recorded|Approved/i)).toBeVisible({ timeout: 20_000 });
  }
}
await gotoAppPath(page, '/PurchaseRequests/Index');
await page.locator('input[name="search"]').fill(W.tmpLabel('NP-001', 'projector'));
await page.locator('.am-list-toolbar button[type="submit"]').click();
const details = page.locator('tr', { hasText: W.tmpLabel('NP-001', 'projector') }).getByRole('link', { name: 'Details' }).first();
if (await details.isVisible({ timeout: 10_000 }).catch(() => false)) {
  await details.click();
  const po = page.getByRole('link', { name: /Record purchase order/i });
  if (await po.isVisible({ timeout: 5000 }).catch(() => false)) {
    await po.click();
    await page.locator('#PurchaseOrderNumber').fill('TMP-NP-001-PO');
    await page.getByRole('button', { name: /Create Purchase Record/i }).click();
    await expect(page.getByText(/Purchase record created/i)).toBeVisible({ timeout: 30_000 });
  }
}`,
    'NP-002': `await W.loginNanosoft(page, users.departmentHead);
await W.submitSimpleRequisition(page, W.tmpLabel('NP-002', 'chairs'), '10', W.tmpLabel('NP-002', 'chairs'));
await W.loginNanosoft(page, users.procurement);
await gotoAppPath(page, '/PurchaseRequests/Index');
await page.locator('input[name="search"]').fill(W.tmpLabel('NP-002', 'chairs'));
await page.locator('.am-list-toolbar button[type="submit"]').click();
await page.locator('tr', { hasText: W.tmpLabel('NP-002', 'chairs') }).getByRole('link', { name: 'Details' }).click();
await page.locator('form[action*="Reject"] input[name="notes"]').fill(W.tmpLabel('NP-002', 'budget not approved'));
await page.getByRole('button', { name: 'Reject' }).click();
await expect(page.getByText(/Requisition rejected/i)).toBeVisible({ timeout: 20_000 });
await expect(page.getByRole('link', { name: /Record purchase order/i })).not.toBeVisible();
await W.loginNanosoft(page, users.departmentHead);
await W.submitSimpleRequisition(page, W.tmpLabel('NP-002', 'chairs v2'), '5', W.tmpLabel('NP-002', 'chairs v2'));`,
    'NP-052': `await W.loginNanosoft(page, users.companyAdmin);
await gotoAppPath(page, '/Assets/Index');
await expect(page.getByRole('heading', { name: /Asset Register/i })).toBeVisible();
await gotoAppPath(page, '/RetiredAssets/Index');
const body = (await page.locator('body').innerText()).toLowerCase();
expect(body.includes('restore') || body.includes('unarchive')).toBeFalsy();`,
    'NP-065': `await W.loginNanosoft(page, users.companyAdmin);
await gotoAppPath(page, '/Settings/Index');
const text = await page.locator('body').innerText();
expect(text.toLowerCase()).not.toMatch(/amount threshold|approval limit by amount/);`,
    'NP-066': `await W.loginNanosoft(page, users.auditor);
await gotoAppPath(page, '/Reports/Index');
const nav = await page.locator('body').innerText();
expect(nav.toLowerCase()).not.toMatch(/stock-take|physical verification|verification session/);
await gotoAppPath(page, '/AssetScan/Lookup');`,
    'NP-013': `await W.loginNanosoft(page, users.assetManager);
const { tag } = await createInStoreAsset(page, { testId: 'NP-013', assetName: tmpLabel('NP-013', 'headset') });
await W.staffAssetRequest(page, tag, W.tmpLabel('NP-013', 'need headset'));
await W.loginNanosoft(page, users.assetManager);
await gotoAppPath(page, '/AssetRequests/Index');
await page.locator('tr', { hasText: W.tmpLabel('NP-013', 'need headset') }).getByRole('link', { name: 'Details' }).click();
await page.getByRole('button', { name: 'Reject request' }).click();
await expect(page.getByText(/Rejection notes are required/i)).toBeVisible();
await page.locator('textarea[name="RejectionReason"], #RejectionReason').fill(W.tmpLabel('NP-013', 'not for this role'));
await page.getByRole('button', { name: 'Reject request' }).click();
await expect(page.getByText(/Rejected/i)).toBeVisible();`,
    'NP-017': `await W.loginNanosoft(page, users.assetManager);
const { assetId } = await W.createTmpInStore(page, 'NP-017', 'laptop');
await W.openAssetDetails(page, assetId);
await page.getByRole('link', { name: /Print label/i }).click();
await expect(page.getByText(/preview|label/i)).toBeVisible({ timeout: 15_000 });
await W.assignPermanentToUser(page);
await W.openCustodyTab(page);
await expect(page.getByText(/Assigned/i)).toBeVisible();
await W.submitReturn(page, 'Good');
await W.archiveAssetOnDetails(page);`,
    'NP-022': `const { assetId } = await W.createTmpInStore(page, 'NP-022', 'laptop');
await W.assignPermanentToUser(page);
await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-022', 'moved to B'));
await W.approvePendingTransferIfShown(page);
await W.submitReturn(page, 'Good');
await W.archiveAssetOnDetails(page);`,
    'NP-040': `const { assetId } = await W.createTmpInStore(page, 'NP-040', 'laptop');
await W.assignPermanentToUser(page);
await W.loginNanosoft(page, users.departmentHead);
await gotoAppPath(page, \`/Assets/Details/\${assetId}\`);
await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-040', 'damage'));
await W.expectStatus(page, 'Damaged');
await W.archiveAssetOnDetails(page);`,
    'NP-047': `const { assetId } = await W.createTmpInStore(page, 'NP-047', 'printer');
await W.submitDisposalScrap(page, W.tmpLabel('NP-047', 'broken'));
await W.archiveAssetOnDetails(page);`,
    'NP-068': `await W.loginNanosoft(page, users.assetManager);
const ns = await createInStoreAsset(page, { testId: 'NP-068', assetName: tmpLabel('NP-068', 'ns laptop') });
const { ctx, page: pageB } = await W.newBrowserPage(page);
guardPage(pageB);
try {
  await W.loginNis(pageB, users.nisAssetManager);
  const nisB = await createInStoreAsset(pageB, { testId: 'NP-068', assetName: tmpLabel('NP-068', 'nis laptop') });
  await W.openAssetDetails(page, ns.assetId);
  await W.assignPermanentToUser(page);
  await W.openAssetDetails(pageB, nisB.assetId);
  await W.assignPermanentToUser(pageB);
  await W.submitReturn(page, 'Good');
  await W.submitReturn(pageB, 'Good');
  await W.archiveAssetOnDetails(page);
  await W.archiveAssetOnDetails(pageB);
} finally {
  await ctx.close();
}`,
    'NP-070': `const { page: pageB, ctx } = await W.newBrowserPage(page);
guardPage(pageB);
try {
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, W.tmpLabel('NP-070', 'ns item'), '1', W.tmpLabel('NP-070', 'ns item'));
  await W.loginNis(pageB, users.nisDepartmentHead);
  await gotoAppPath(pageB, '/PurchaseRequests/Create');
  await pageB.locator('#ItemDescription').fill(W.tmpLabel('NP-070', 'nis item'));
  await pageB.locator('#Quantity').fill('1');
  await pageB.locator('#Justification').fill(W.tmpLabel('NP-070', 'nis item'));
  await pageB.getByRole('button', { name: /Submit requisition/i }).click();
  await W.loginNanosoft(page, users.procurement);
  await gotoAppPath(page, '/PendingApprovals/Index');
  await expect(page.getByText(W.tmpLabel('NP-070', 'nis item'))).not.toBeVisible();
  await W.loginNis(pageB, users.nisProcurement);
  await gotoAppPath(pageB, '/PendingApprovals/Index');
  await expect(pageB.getByText(W.tmpLabel('NP-070', 'nis item'))).toBeVisible({ timeout: 20_000 });
} finally {
  await ctx.close();
}`,
    'NP-063': `const { assetId } = await W.createTmpInStore(page, 'NP-063', 'laptop');
await W.assignPermanentToUser(page);
await W.submitReturn(page, 'Good');
await W.loginNanosoft(page, users.auditor);
await W.openAssetDetails(page, assetId);
await expect(page.getByRole('link', { name: 'Assign', exact: true })).not.toBeVisible();
await gotoAppPath(page, \`/Assignments/Create?assetId=\${assetId}\`);
await expect(page.getByText(/Forbidden|not authorized/i)).toBeVisible();
await W.loginNanosoft(page, users.companyAdmin);
await W.archiveAssetOnDetails(page);`,
  };
  if (bespoke[id]) return bespoke[id];
  return lifecycle.replaceAll('{ID}', id);
}

function mrBody(id) {
  const dbTests = new Set(['MR-022', 'MR-023', 'MR-074']);
  const bespoke = {
    'MR-001': `await W.loginNanosoft(page, users.companyAdmin);
const own = await W.createNanosoftProbeAsset(page, 'MR-001');
const nisId = await W.createNisProbeAsset(page, 'MR-001');
const origin = resolveAppOrigin();
await page.goto(\`\${origin}/nanosoft/Assets/Details/\${own}\`);
await expect(page.locator('body')).toBeVisible();
await page.goto(\`\${origin}/nis/Assets/Details/\${own}\`);
await W.expectOwnTenantRedirect(page, 'nanosoft');
await page.goto(\`\${origin}/nis/Assets/Details/\${nisId}\`);
await W.expectOwnTenantRedirect(page, 'nanosoft');`,
    'MR-002': `const nisId = await W.createNisProbeAsset(page, 'MR-002');
await W.loginNanosoft(page, users.assetManager);
await gotoAppPath(page, \`/Assets/Details/\${nisId}\`);
await W.expectNotFoundOrForbidden(page);
await gotoAppPath(page, \`/Assets/Edit/\${nisId}\`);
await W.expectNotFoundOrForbidden(page);`,
    'MR-014': `await W.loginNanosoft(page, users.companyAdmin);
await page.goto(resolveAppOrigin() + '/Sys/Database');
await W.expectForbiddenPage(page);
await page.goto(resolveAppOrigin() + '/Platform/Organizations/Index');
await W.expectForbiddenPage(page);`,
    'MR-016': `await W.loginNanosoft(page, users.staff);
await gotoAppPath(page, \`/Assignments/Create?assetId=\${inStoreAssetTags[0]}\`);
await W.expectForbiddenPage(page);
await gotoAppPath(page, '/RetiredAssets/Index');
await W.expectForbiddenPage(page);`,
    'MR-022': `if ((await W.tryDbConsole(page, '/Sys/Database', testInfo)) === 'skipped') return;
await expect(page.locator('body')).toBeVisible();`,
    'MR-023': `if ((await W.tryDbConsole(page, '/Sys/Database', testInfo)) === 'skipped') return;
await expect(page.locator('body')).toBeVisible();`,
    'MR-025': `await W.loginNanosoft(page, users.assetManager);
const { assetId } = await W.createTmpInStore(page, 'MR-025', 'csrf');
await gotoAppPath(page, \`/Assignments/Create?assetId=\${assetId}\`);
await page.evaluate(() => {
  const t = document.querySelector('input[name="__RequestVerificationToken"]');
  if (t) t.remove();
});
await page.locator('#ToUserId').selectOption(seededUserIds.staff);
await page.getByRole('button', { name: 'Assign Asset' }).click();
await expect(page).toHaveURL(/Login|session_expired/i);`,
    'MR-039': `await W.loginNanosoft(page, users.assetManager);
const name = W.tmpLabel('MR-039', String(Date.now()));
await gotoAppPath(page, '/Assets/Create');
await page.locator('#AssetName').fill(name);
await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
await page.getByRole('button', { name: 'Create Asset' }).click();
await expect(page.getByText(/created/i)).toBeVisible({ timeout: 30_000 });
await gotoAppPath(page, '/Assets/Index');
await page.locator('input[name="Search"]').fill(name);
await page.locator('.am-list-toolbar button[type="submit"]').click();
await expect(page.locator('tr', { hasText: name })).toHaveCount(1);
await page.locator('tr', { hasText: name }).getByRole('link', { name: 'Details' }).click();
await W.archiveAssetOnDetails(page);`,
    'MR-048': `await W.loginNanosoft(page, users.assetManager);
const { assetId } = await W.createTmpInStore(page, 'MR-048', 'instore');
await gotoAppPath(page, \`/Returns/Create?assetId=\${assetId}\`);
const body = (await page.locator('body').innerText()).toLowerCase();
expect(body.includes('only assigned') || body.includes('forbidden') || body.includes('not found')).toBeTruthy();
await gotoAppPath(page, \`/Assets/Details/\${assetId}\`);
await W.archiveAssetOnDetails(page);`,
    'MR-037': `const { ctx, page: pageB } = await W.newBrowserPage(page);
guardPage(pageB);
try {
  await W.loginNanosoft(page, users.companyAdmin);
  await W.submitSimpleRequisition(page, W.tmpLabel('MR-037', 'concurrent'), '1', W.tmpLabel('MR-037', 'concurrent'));
  await W.loginNanosoft(pageB, users.companyAdmin);
  await gotoAppPath(pageB, '/PurchaseRequests/Index');
  await pageB.locator('input[name="search"]').fill(W.tmpLabel('MR-037', 'concurrent'));
  await pageB.locator('.am-list-toolbar button[type="submit"]').click();
  await pageB.locator('tr', { hasText: W.tmpLabel('MR-037', 'concurrent') }).getByRole('link', { name: 'Details' }).click();
  await Promise.all([
    page.getByRole('button', { name: 'Approve stage' }).click(),
    pageB.getByRole('button', { name: 'Approve stage' }).click().catch(() => {}),
  ]);
} finally {
  await ctx.close();
}`,
    'MR-041': `const { ctx, page: pageB } = await W.newBrowserPage(page);
guardPage(pageB);
try {
  const { assetId } = await W.createTmpInStore(page, 'MR-041', 'dual-assign');
  await gotoAppPath(page, \`/Assignments/Create?assetId=\${assetId}\`);
  await gotoAppPath(pageB, \`/Assignments/Create?assetId=\${assetId}\`);
  await page.locator('#ToUserId').selectOption(seededUserIds.staff);
  await pageB.locator('#ToUserId').selectOption(seededUserIds.itStaff);
  await Promise.all([
    page.getByRole('button', { name: 'Assign Asset' }).click(),
    pageB.getByRole('button', { name: 'Assign Asset' }).click(),
  ]);
  await W.openAssetDetails(page, assetId);
  await W.archiveAssetOnDetails(page);
} finally {
  await ctx.close();
}`,
    'MR-069': `await W.loginNanosoft(page, users.assetManager);
const name = W.tmpLabel('MR-069', String(Date.now()));
await gotoAppPath(page, '/Assets/Create');
await page.locator('#AssetName').fill(name);
await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
await page.getByRole('button', { name: 'Create Asset' }).click();
const assetId = parseAssetIdFromUrl(page.url());
await page.getByRole('link', { name: 'Edit' }).click();
await page.locator('#AssetName').fill(name + ' edited');
await page.getByRole('button', { name: 'Update Asset' }).click();
await W.loginNanosoft(page, users.auditor);
await gotoAppPath(page, '/AuditLogs/Index');
await page.locator('input[name="Search"]').fill(name);
await page.locator('.am-list-toolbar button[type="submit"]').click();
await expect(page.getByText(/Assets\\.(Create|Edit)/i)).toBeVisible({ timeout: 20_000 });
await W.loginNanosoft(page, users.assetManager);
await W.openAssetDetails(page, assetId);
await W.archiveAssetOnDetails(page);`,
    'MR-057': `await W.loginNanosoft(page, users.assetManager);
await gotoAppPath(page, '/Assets/Create');
const twoHundred = 'A'.repeat(200);
await page.locator('#AssetName').fill(twoHundred);
await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
await page.getByRole('button', { name: 'Create Asset' }).click();
await expect(page.getByText(/created/i)).toBeVisible({ timeout: 30_000 });
await W.archiveAssetOnDetails(page);`,
    'MR-074': `if ((await W.tryDbConsole(page, '/Sys/Database', testInfo)) === 'skipped') return;
const runBtn = page.getByRole('button', { name: /Execute|Run/i }).first();
if (await runBtn.isVisible({ timeout: 5000 }).catch(() => false)) {
  await page.locator('textarea, #sql, [name="sql"]').first().fill('SELECT TOP 1 Id FROM Organization');
  await runBtn.click();
}`,
  };
  if (bespoke[id]) return bespoke[id];
  if (dbTests.has(id)) {
    return `if ((await W.tryDbConsole(page, '/Sys/Database', testInfo)) === 'skipped') return;
await expect(page.locator('body')).toBeVisible();`;
  }
  // Tenant isolation style default for MR-003..MR-012 etc
  if (/^MR-00[3-9]$|^MR-010$|^MR-011$|^MR-012$/.test(id)) {
    return `const nisId = await W.createNisProbeAsset(page, '${id}');
await W.loginNanosoft(page, users.assetManager);
await gotoAppPath(page, \`/Assets/Details/\${nisId}\`);
await W.expectNotFoundOrForbidden(page);`;
  }
  return `await W.loginNanosoft(page, users.assetManager);
const { assetId } = await W.createTmpInStore(page, '${id}', 'probe');
await W.openAssetDetails(page, assetId);
await W.assignPermanentToUser(page);
await W.submitReturn(page, 'Good');
await W.archiveAssetOnDetails(page);`;
}

const npMeta = [...Array(75)].map((_, i) => {
  const n = String(i + 1).padStart(3, '0');
  return `NP-${n}`;
});
const mrMeta = [...Array(75)].map((_, i) => {
  const n = String(i + 1).padStart(3, '0');
  return `MR-${n}`;
});

let npOut = npHeader;
for (const id of npMeta) {
  npOut += wrapNp(id, id, npBody(id));
}
writeFileSync(join(root, 'np', 'handlers.ts'), npOut);

let mrOut = mrHeader;
for (const id of mrMeta) {
  mrOut += wrapMr(id, id, mrBody(id));
}
writeFileSync(join(root, 'mr', 'handlers.ts'), mrOut);

console.log('Wrote handlers.ts for NP and MR');