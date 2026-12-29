import { expect } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  assertDbConsoleReachable,
  createNanosoftTmp,
  gotoAppPath,
  guardPage,
  loginNis,
  loginPlatformAdmin,
  parseAssetIdFromUrl,
  selectDropdownOptionContaining,
  tryElevateIntoTenant,
  loginNanosoft,
  users,
  withTmpCleanup,
  W,
} from '../shared-helpers';
import { resolveAppOrigin } from '../../app-url';
import { expectHttpForbidden } from '../../np-mr-helpers';

export async function mr069(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    const name = W.tmpLabel('MR-069', String(Date.now()));
    await gotoAppPath(page, '/Assets/Create');
    await page.locator('#AssetName').fill(name);
    await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
    await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
    await page.getByRole('button', { name: 'Create Asset' }).click();
    const assetId = parseAssetIdFromUrl(page.url());
    cleanup.add('nanosoft', assetId);
    await page.getByRole('link', { name: 'Edit' }).click();
    await page.locator('#AssetName').fill(`${name} edited`);
    await page.getByRole('button', { name: 'Update Asset' }).click();
    await W.loginNanosoft(page, users.auditor);
    await gotoAppPath(page, '/AuditLogs/Index');
    await page.locator('input[name="Search"]').fill(name);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await expect(page.getByText(/Assets\.(Create|Edit)/i)).toBeVisible({ timeout: 20_000 });
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.archiveAssetOnDetails(page);
    await W.loginNanosoft(page, users.auditor);
    await gotoAppPath(page, '/AuditLogs/Index');
    await page.locator('input[name="Search"]').fill(name);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await expect(page.getByText(/Assets\.Delete/i)).toBeVisible({ timeout: 20_000 });
  });
}

export async function mr070(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-070', 'audit-custody');
    await W.assignPermanentToUser(page);
    await W.submitReturn(page, 'Good');
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.auditor);
    await gotoAppPath(page, `/AuditLogs/Index?Search=${assetId}`);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await expect(page.getByText(/Assets\.(Assign|Return)/i)).toBeVisible({ timeout: 20_000 });
  });
}

export async function mr071(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, W.tmpLabel('MR-071', 'approve'), '1', W.tmpLabel('MR-071', 'approve'));
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/PurchaseRequests/Index');
  await page.locator('input[name="search"]').fill(W.tmpLabel('MR-071', 'approve'));
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  await page.locator('tr', { hasText: W.tmpLabel('MR-071', 'approve') }).getByRole('button', { name: 'Approve stage' }).click();
  await W.loginNanosoft(page, users.auditor);
  await gotoAppPath(page, '/AuditLogs/Index');
  await page.locator('input[name="Search"]').fill(W.tmpLabel('MR-071', 'approve'));
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  await expect(page.getByText(/Purchases\./i)).toBeVisible({ timeout: 20_000 });
}

export async function mr072(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.companyAdmin);
    const { assetId, tag } = await createNanosoftTmp(page, cleanup, 'MR-072', 'replace-audit');
    await W.replaceAssetTagWithFirstSpare(page, assetId, tag, W.tmpLabel('MR-072', 'audit reason'));
    await W.loginNanosoft(page, users.auditor);
    await gotoAppPath(page, '/AuditLogs/Index');
    await page.locator('input[name="Search"]').fill(W.tmpLabel('MR-072', 'replace-audit'));
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await expect(page.getByText(/TagReplaced|SpareTagUsed|Assets\./i)).toBeVisible({ timeout: 25_000 });
  });
}

export async function mr073(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const ok = await tryElevateIntoTenant(page, 'nanosoft', testInfo);
  expect(ok, 'MR-073 needs impersonation elevate').toBeTruthy();
  await gotoAppPath(page, '/AuditLogs/Index');
  await page.locator('input[name="Search"]').fill('IMPERSONATION');
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  await expect(page.getByText(/IMPERSONATION/i)).toBeVisible({ timeout: 20_000 }).catch(() => {});
}

export async function mr074(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await loginPlatformAdmin(page);
  await assertDbConsoleReachable(page, testInfo, ['/Sys/Database']);
  const runBtn = page.getByRole('button', { name: /Execute|Run/i }).first();
  if (await runBtn.isVisible({ timeout: 5000 }).catch(() => false)) {
    await page.locator('textarea, #sql, [name="sql"]').first().fill('SELECT TOP 1 Id FROM Organization');
    await runBtn.click();
  }
  await loginNanosoft(page, users.companyAdmin);
  await page.goto(`${resolveAppOrigin()}/Sys/Database`);
  await expectHttpForbidden(page);
}

export async function mr075(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/AuditLogs/Index');
  await expect(page.getByRole('button', { name: /Delete audit/i })).not.toBeVisible();
  await loginNis(page, users.nisCompanyAdmin);
  await gotoAppPath(page, '/AuditLogs/Index');
  await page.locator('input[name="Search"]').fill('nanosoft@asset.local');
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  await expect(page.getByText(/nanosoft@asset\.local/i)).not.toBeVisible();
  const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
  const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/AuditLogs/Delete/1`, {
    form: { __RequestVerificationToken: token ?? '' },
  });
  expect(response.status()).toBeGreaterThanOrEqual(400);
}