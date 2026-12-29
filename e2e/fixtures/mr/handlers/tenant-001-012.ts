import { expect } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  assignAssetOnCreateForm,
  createNanosoftTmp,
  createNisRequisitionId,
  createNisTmp,
  expectAssetNotFound,
  expectNotFoundOrForbidden,
  expectOwnTenantRedirect,
  firstDepartmentId,
  firstUserDetailsId,
  gotoAppPath,
  gotoOriginPath,
  guardPage,
  loginNanosoft,
  loginNis,
  openTenantAbsolute,
  probeNisAssetId,
  resolveAppOrigin,
  tryElevateIntoTenant,
  uploadTinyDocument,
  users,
  withTmpCleanup,
  W,
} from '../shared-helpers';
import { seededUserIds } from '../../users';
import { rejectRequisitionByItemIfPending } from '../../tmp-requisition-cleanup';

export async function mr001(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await loginNanosoft(page, users.companyAdmin);
    const own = await createNanosoftTmp(page, cleanup, 'MR-001', 'own');
    const nisId = await probeNisAssetId(page, 'MR-001');
    cleanup.add('nis', nisId);
    const origin = resolveAppOrigin();
    await page.goto(`${origin}/nanosoft/Assets/Details/${own.assetId}`);
    await expect(page.locator('body')).toBeVisible();
    await page.goto(`${origin}/nis/Assets/Details/${own.assetId}`);
    await expectOwnTenantRedirect(page, 'nanosoft');
    await page.goto(`${origin}/nis/Assets/Details/${nisId}`);
    await expectOwnTenantRedirect(page, 'nanosoft');
    await page.goto(`${origin}/NIS/Assets/Details/${nisId}`);
    await expectOwnTenantRedirect(page, 'nanosoft');
  });
}

export async function mr002(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId, tag } = await createNisTmp(page, cleanup, 'MR-002', 'foreign');
    await loginNanosoft(page, users.assetManager);
    await gotoAppPath(page, `/Assets/Details/${assetId}`);
    await expectNotFoundOrForbidden(page);
    await gotoAppPath(page, `/Assets/Edit/${assetId}`);
    await expectNotFoundOrForbidden(page);
    await gotoAppPath(page, `/Assets/Details/${tag}`);
    await expectNotFoundOrForbidden(page);
  });
}

export async function mr003(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const nano = await createNanosoftTmp(page, cleanup, 'MR-003', 'assign-probe');
    await assignAssetOnCreateForm(page, nano.assetId, seededUserIds.staff);
    await loginNis(page, users.nisCompanyAdmin);
    await gotoAppPath(page, `/Assignments/Index?assetId=${nano.assetId}`);
    await expectNotFoundOrForbidden(page);
    await gotoAppPath(page, `/Assignments/Create?assetId=${nano.assetId}`);
    const body = (await page.locator('body').innerText()).toLowerCase();
    const blocked =
      body.includes('asset not found') ||
      body.includes('not found') ||
      body.includes('forbidden') ||
      !(await page.locator(`#AssetId option[value="${nano.assetId}"]`).isVisible().catch(() => false));
    expect(blocked).toBeTruthy();
  });
}

export async function mr004(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const item = W.tmpLabel('MR-004', 'foreign-req');
  const reqId = await createNisRequisitionId(page, 'MR-004');
  await loginNanosoft(page, users.procurement);
  await gotoAppPath(page, `/PurchaseRequests/Details/${reqId}`);
  await expectNotFoundOrForbidden(page);
  await gotoAppPath(page, `/PurchaseRequests/DownloadAttachment/${reqId}`);
  await expectNotFoundOrForbidden(page);
  await gotoAppPath(page, `/PurchaseRequests/DownloadDocument/${reqId}`);
  await expectNotFoundOrForbidden(page);
  await rejectRequisitionByItemIfPending(page, 'nis', item, W.tmpLabel('MR-004', 'cleanup'));
}

export async function mr005(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const nisId = await probeNisAssetId(page, 'MR-005');
    cleanup.add('nis', nisId);
    await loginNanosoft(page, users.assetManager);
    await gotoAppPath(page, `/Purchases/Details/${nisId}`);
    await expectNotFoundOrForbidden(page);
    await gotoAppPath(page, `/Purchases/Receive/${nisId}`);
    await expectNotFoundOrForbidden(page);
  });
}

export async function mr006(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.companyAdmin);
  const deptId = await firstDepartmentId(page);
  await loginNis(page, users.nisCompanyAdmin);
  await gotoAppPath(page, `/Departments/Details/${deptId}`);
  await expectNotFoundOrForbidden(page);
  await gotoAppPath(page, `/Departments/Edit/${deptId}`);
  await expectNotFoundOrForbidden(page);
  await gotoAppPath(page, `/Departments/KindChangeImpact?id=${deptId}&kind=2`);
  await expectNotFoundOrForbidden(page);
}

export async function mr007(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNis(page, users.nisCompanyAdmin);
  const nisUserId = await firstUserDetailsId(page);
  await loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, `/Users/Details/${nisUserId}`);
  await expectNotFoundOrForbidden(page);
  await gotoAppPath(page, `/Users/Edit/${nisUserId}`);
  await expectNotFoundOrForbidden(page);
  await gotoAppPath(page, '/Users/Index?search=nis@');
  await expect(page.getByText(/nis@asset\.local/i)).not.toBeVisible();
}

export async function mr008(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const nano = await createNanosoftTmp(page, cleanup, 'MR-008', 'photo-probe');
    await gotoAppPath(page, `/Assets/Details/${nano.assetId}`);
    await uploadTinyDocument(page);
    await loginNis(page, users.nisCompanyAdmin);
    await gotoAppPath(page, `/AssetPhotos/Thumb?id=${nano.assetId}`);
    await expectNotFoundOrForbidden(page);
    await gotoAppPath(page, `/AssetPhotos/List?id=${nano.assetId}`);
    const listBody = await page.locator('body').innerText();
    expect(listBody.includes('[]') || listBody.toLowerCase().includes('not found') || listBody === '').toBeTruthy();
    await gotoAppPath(page, `/AssetPhotos/Index?ids=${nano.assetId}`);
    await expectNotFoundOrForbidden(page);
  });
}

export async function mr009(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const nis = await createNisTmp(page, cleanup, 'MR-009', 'audit-probe');
    await loginNanosoft(page, users.auditor);
    await gotoAppPath(page, `/AuditLogs/Index?RelatedAssetId=${nis.assetId}`);
    await expectNotFoundOrForbidden(page);
    await gotoAppPath(page, `/AuditLogs/Index?Search=${encodeURIComponent(nis.tag)}`);
    await expect(page.getByText(nis.tag)).not.toBeVisible();
  });
}

export async function mr010(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNis(page, users.nisCompanyAdmin);
  const foreignDept = await firstDepartmentId(page);
  await loginNanosoft(page, users.finance);
  await gotoAppPath(page, '/Reports/Index');
  await page.route('**/Reports/Preview**', async (route) => {
    const post = route.request().postData() ?? '';
    const body = post.includes('DepartmentId')
      ? post.replace(/DepartmentId=\d+/, `DepartmentId=${foreignDept}`)
      : `${post}&DepartmentId=${foreignDept}`;
    await route.continue({ postData: body });
  });
  const previewBtn = page.getByRole('button', { name: /Preview|Run preview/i }).first();
  if (await previewBtn.isVisible({ timeout: 5000 }).catch(() => false)) {
    await previewBtn.click();
  }
  const text = (await page.locator('body').innerText()).toLowerCase();
  expect(text.includes('nis') || text.includes(foreignDept.toString())).toBeFalsy();
}

export async function mr011(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const elevated = await tryElevateIntoTenant(page, 'nanosoft', testInfo);
  if (!elevated) {
    return;
  }
  await withTmpCleanup(page, async (cleanup) => {
    const own = await createNanosoftTmp(page, cleanup, 'MR-011', 'own');
    const nisId = await probeNisAssetId(page, 'MR-011');
    cleanup.add('nis', nisId);
    const origin = resolveAppOrigin();
    await page.goto(`${origin}/nanosoft/Assets/Details/${own.assetId}`);
    await expect(page.locator('body')).toBeVisible();
    await page.goto(`${origin}/nis/Assets/Details/${nisId}`);
    await expectOwnTenantRedirect(page, 'nanosoft');
    await page.goto(`${origin}/nis/Assets/Index`);
    await expectOwnTenantRedirect(page, 'nanosoft');
  });
}

export async function mr012(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const nis = await createNisTmp(page, cleanup, 'MR-012', 'tenantless');
    await loginNanosoft(page, users.staff);
    await gotoOriginPath(page, `/Assets/Details/${nis.assetId}`);
    await expect(page).toHaveURL(/\/nanosoft\/Assets\/Details/i);
    await expectAssetNotFound(page);
    await gotoOriginPath(page, `/AssetScan/Lookup?code=${encodeURIComponent(nis.tag)}`);
    await expectAssetNotFound(page);
    await gotoOriginPath(page, `/Sys/Assets/Details/${nis.assetId}`);
    await expectNotFoundOrForbidden(page);
    await page.goto(`${resolveAppOrigin()}/Platform/Organizations`);
    await expect(page).toHaveURL(/Platform\/Organizations/i);
  });
}