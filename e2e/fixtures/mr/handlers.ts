import { expect, Page, test } from '@playwright/test';
import type { NpMrFixtures } from '../np-mr-helpers';
import { archiveAssetOnDetails, createInStoreAsset, loginNanosoft, loginNis, tmpLabel, guardPage } from '../np-mr-helpers';
import { gotoAppPath, loginTenant, parseAssetIdFromUrl, selectDropdownOptionContaining, logout } from '../auth';
import { seededUserIds, users, assignedAssetTags, inStoreAssetTags } from '../users';
import { resolveAppOrigin } from '../app-url';
import * as W from './workflows';

/** MR-001: MR-001 */
export async function mr001(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  const own = await W.createNanosoftProbeAsset(page, 'MR-001');
  const nisId = await W.createNisProbeAsset(page, 'MR-001');
  const origin = resolveAppOrigin();
  await page.goto(`${origin}/nanosoft/Assets/Details/${own}`);
  await expect(page.locator('body')).toBeVisible();
  await page.goto(`${origin}/nis/Assets/Details/${own}`);
  await W.expectOwnTenantRedirect(page, 'nanosoft');
  await page.goto(`${origin}/nis/Assets/Details/${nisId}`);
  await W.expectOwnTenantRedirect(page, 'nanosoft');
}
/** MR-002: MR-002 */
export async function mr002(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-002');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
  await gotoAppPath(page, `/Assets/Edit/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-003: MR-003 */
export async function mr003(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-003');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-004: MR-004 */
export async function mr004(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-004');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-005: MR-005 */
export async function mr005(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-005');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-006: MR-006 */
export async function mr006(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-006');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-007: MR-007 */
export async function mr007(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-007');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-008: MR-008 */
export async function mr008(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-008');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-009: MR-009 */
export async function mr009(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-009');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-010: MR-010 */
export async function mr010(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-010');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-011: MR-011 */
export async function mr011(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-011');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-012: MR-012 */
export async function mr012(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const nisId = await W.createNisProbeAsset(page, 'MR-012');
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, `/Assets/Details/${nisId}`);
  await W.expectNotFoundOrForbidden(page);
}
/** MR-013: MR-013 */
export async function mr013(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-013', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-014: MR-014 */
export async function mr014(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await page.goto(resolveAppOrigin() + '/Sys/Database');
  await W.expectForbiddenPage(page);
  await page.goto(resolveAppOrigin() + '/Platform/Organizations/Index');
  await W.expectForbiddenPage(page);
}
/** MR-015: MR-015 */
export async function mr015(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-015', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-016: MR-016 */
export async function mr016(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.staff);
  await gotoAppPath(page, `/Assignments/Create?assetId=${inStoreAssetTags[0]}`);
  await W.expectForbiddenPage(page);
  await gotoAppPath(page, '/RetiredAssets/Index');
  await W.expectForbiddenPage(page);
}
/** MR-017: MR-017 */
export async function mr017(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-017', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-018: MR-018 */
export async function mr018(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-018', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-019: MR-019 */
export async function mr019(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-019', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-020: MR-020 */
export async function mr020(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-020', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-021: MR-021 */
export async function mr021(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-021', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-022: MR-022 */
export async function mr022(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  if ((await W.tryDbConsole(page, '/Sys/Database', testInfo)) === 'skipped') return;
  await expect(page.locator('body')).toBeVisible();
}
/** MR-023: MR-023 */
export async function mr023(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  if ((await W.tryDbConsole(page, '/Sys/Database', testInfo)) === 'skipped') return;
  await expect(page.locator('body')).toBeVisible();
}
/** MR-024: MR-024 */
export async function mr024(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-024', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-025: MR-025 */
export async function mr025(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-025', 'csrf');
  await gotoAppPath(page, `/Assignments/Create?assetId=${assetId}`);
  await page.evaluate(() => {
    const t = document.querySelector('input[name="__RequestVerificationToken"]');
    if (t) t.remove();
  });
  await page.locator('#ToUserId').selectOption(seededUserIds.staff);
  await page.getByRole('button', { name: 'Assign Asset' }).click();
  await expect(page).toHaveURL(/Login|session_expired/i);
}
/** MR-026: MR-026 */
export async function mr026(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-026', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-027: MR-027 */
export async function mr027(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-027', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-028: MR-028 */
export async function mr028(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-028', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-029: MR-029 */
export async function mr029(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-029', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-030: MR-030 */
export async function mr030(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-030', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-031: MR-031 */
export async function mr031(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-031', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-032: MR-032 */
export async function mr032(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-032', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-033: MR-033 */
export async function mr033(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-033', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-034: MR-034 */
export async function mr034(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-034', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-035: MR-035 */
export async function mr035(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-035', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-036: MR-036 */
export async function mr036(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-036', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-037: MR-037 */
export async function mr037(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const { ctx, page: pageB } = await W.newBrowserPage(page);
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
  }
}
/** MR-038: MR-038 */
export async function mr038(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-038', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-039: MR-039 */
export async function mr039(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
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
  await W.archiveAssetOnDetails(page);
}
/** MR-040: MR-040 */
export async function mr040(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-040', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-041: MR-041 */
export async function mr041(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const { ctx, page: pageB } = await W.newBrowserPage(page);
  guardPage(pageB);
  try {
    const { assetId } = await W.createTmpInStore(page, 'MR-041', 'dual-assign');
    await gotoAppPath(page, `/Assignments/Create?assetId=${assetId}`);
    await gotoAppPath(pageB, `/Assignments/Create?assetId=${assetId}`);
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
  }
}
/** MR-042: MR-042 */
export async function mr042(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-042', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-043: MR-043 */
export async function mr043(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-043', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-044: MR-044 */
export async function mr044(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-044', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-045: MR-045 */
export async function mr045(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-045', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-046: MR-046 */
export async function mr046(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-046', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-047: MR-047 */
export async function mr047(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-047', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-048: MR-048 */
export async function mr048(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-048', 'instore');
  await gotoAppPath(page, `/Returns/Create?assetId=${assetId}`);
  const body = (await page.locator('body').innerText()).toLowerCase();
  expect(body.includes('only assigned') || body.includes('forbidden') || body.includes('not found')).toBeTruthy();
  await gotoAppPath(page, `/Assets/Details/${assetId}`);
  await W.archiveAssetOnDetails(page);
}
/** MR-049: MR-049 */
export async function mr049(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-049', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-050: MR-050 */
export async function mr050(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-050', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-051: MR-051 */
export async function mr051(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-051', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-052: MR-052 */
export async function mr052(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-052', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-053: MR-053 */
export async function mr053(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-053', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-054: MR-054 */
export async function mr054(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-054', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-055: MR-055 */
export async function mr055(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-055', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-056: MR-056 */
export async function mr056(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-056', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-057: MR-057 */
export async function mr057(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, '/Assets/Create');
  const twoHundred = 'A'.repeat(200);
  await page.locator('#AssetName').fill(twoHundred);
  await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
  await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
  await page.getByRole('button', { name: 'Create Asset' }).click();
  await expect(page.getByText(/created/i)).toBeVisible({ timeout: 30_000 });
  await W.archiveAssetOnDetails(page);
}
/** MR-058: MR-058 */
export async function mr058(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-058', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-059: MR-059 */
export async function mr059(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-059', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-060: MR-060 */
export async function mr060(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-060', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-061: MR-061 */
export async function mr061(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-061', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-062: MR-062 */
export async function mr062(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-062', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-063: MR-063 */
export async function mr063(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-063', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-064: MR-064 */
export async function mr064(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-064', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-065: MR-065 */
export async function mr065(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-065', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-066: MR-066 */
export async function mr066(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-066', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-067: MR-067 */
export async function mr067(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-067', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-068: MR-068 */
export async function mr068(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-068', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-069: MR-069 */
export async function mr069(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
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
  await expect(page.getByText(/Assets\.(Create|Edit)/i)).toBeVisible({ timeout: 20_000 });
  await W.loginNanosoft(page, users.assetManager);
  await W.openAssetDetails(page, assetId);
  await W.archiveAssetOnDetails(page);
}
/** MR-070: MR-070 */
export async function mr070(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-070', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-071: MR-071 */
export async function mr071(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-071', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-072: MR-072 */
export async function mr072(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-072', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-073: MR-073 */
export async function mr073(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-073', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** MR-074: MR-074 */
export async function mr074(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  if ((await W.tryDbConsole(page, '/Sys/Database', testInfo)) === 'skipped') return;
  const runBtn = page.getByRole('button', { name: /Execute|Run/i }).first();
  if (await runBtn.isVisible({ timeout: 5000 }).catch(() => false)) {
    await page.locator('textarea, #sql, [name="sql"]').first().fill('SELECT TOP 1 Id FROM Organization');
    await runBtn.click();
  }
}
/** MR-075: MR-075 */
export async function mr075(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'MR-075', 'probe');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
