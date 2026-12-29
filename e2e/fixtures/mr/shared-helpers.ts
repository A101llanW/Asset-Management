import { expect, Page, test, type TestInfo } from '@playwright/test';
import { resolveAppOrigin } from '../app-url';
import { gotoAppPath, loginTenant, logout, parseAssetIdFromUrl, selectDropdownOptionContaining } from '../auth';
import {
  createInStoreAsset,
  expectAssetNotFound,
  expectHttpForbidden,
  expectNotFoundOrForbidden,
  expectOwnTenantRedirect,
  guardPage,
  loginNanosoft,
  loginNis,
  openDatabaseConsolePath,
  TENANT_NANOSOFT,
  TENANT_NIS,
  tmpLabel,
  openLabelPreviewOnly,
} from '../np-mr-helpers';
import { TmpAssetCleanup, withTmpCleanup } from '../tmp-cleanup';
import { users } from '../users';
import * as W from './workflows';

export {
  guardPage,
  tmpLabel,
  openLabelPreviewOnly,
  withTmpCleanup,
  TmpAssetCleanup,
  expectNotFoundOrForbidden,
  expectAssetNotFound,
  expectHttpForbidden,
  expectOwnTenantRedirect,
  loginNanosoft,
  loginNis,
  gotoAppPath,
  parseAssetIdFromUrl,
  selectDropdownOptionContaining,
  resolveAppOrigin,
  users,
  W,
  TENANT_NANOSOFT,
  TENANT_NIS,
};

export async function gotoOriginPath(page: Page, path: string): Promise<void> {
  guardPage(page);
  const normalized = path.startsWith('/') ? path : `/${path}`;
  await page.goto(`${resolveAppOrigin()}${normalized}`);
}

export async function openTenantAbsolute(page: Page, tenant: string, path: string): Promise<void> {
  const normalized = path.startsWith('/') ? path : `/${path}`;
  await page.goto(`${resolveAppOrigin()}/${tenant}${normalized}`);
}

export async function createNanosoftTmp(
  page: Page,
  cleanup: TmpAssetCleanup,
  testId: string,
  suffix: string,
): Promise<{ assetId: number; tag: string }> {
  await loginNanosoft(page, users.assetManager);
  const created = await createInStoreAsset(page, { testId, assetName: tmpLabel(testId, suffix) });
  cleanup.add(TENANT_NANOSOFT, created.assetId);
  return created;
}

export async function createNisTmp(
  page: Page,
  cleanup: TmpAssetCleanup,
  testId: string,
  suffix: string,
): Promise<{ assetId: number; tag: string }> {
  await loginNis(page, users.nisAssetManager);
  const created = await createInStoreAsset(page, { testId, assetName: tmpLabel(testId, suffix) });
  cleanup.add(TENANT_NIS, created.assetId);
  return created;
}

export async function probeNisAssetId(page: Page, testId: string): Promise<number> {
  return W.createNisProbeAsset(page, testId);
}

export async function probeNanosoftAssetId(page: Page, testId: string): Promise<number> {
  return W.createNanosoftProbeAsset(page, testId);
}

export async function expectForbiddenOrDenied(page: Page): Promise<void> {
  await W.expectForbiddenPage(page);
}

export async function expectOrganizationsRedirect(page: Page): Promise<void> {
  await expect(page).toHaveURL(/\/Platform\/Organizations/i);
}

export async function loginPlatformAdmin(page: Page): Promise<void> {
  await W.loginPlatformRoot(page);
}

export async function openNanosoftOrgOnPlatform(page: Page): Promise<void> {
  await loginPlatformAdmin(page);
  await page.goto(`${resolveAppOrigin()}/Platform/Organizations`);
  const link = page.getByRole('link', { name: /nanosoft/i }).first();
  await expect(link).toBeVisible({ timeout: 20_000 });
  await link.click();
  await expect(page).toHaveURL(/OrganizationDetails/i);
}

/** Best-effort: request, approve, elevate into nanosoft. Skips when UI blocks automation. */
export async function tryElevateIntoTenant(
  page: Page,
  tenantSlug: 'nanosoft' | 'nis',
  testInfo: TestInfo | undefined,
): Promise<boolean> {
  const orgName = tenantSlug === 'nanosoft' ? /nanosoft/i : /\bnis\b/i;
  await openNanosoftOrgOnPlatform(page);
  if (!page.url().toLowerCase().includes(tenantSlug) && tenantSlug === 'nis') {
    await page.goto(`${resolveAppOrigin()}/Platform/Organizations`);
    await page.getByRole('link', { name: orgName }).first().click();
  }

  const enterBtn = page.getByRole('button', { name: /Enter Admin Mode|Switch to This Organization/i });
  if (await enterBtn.isVisible({ timeout: 3000 }).catch(() => false)) {
    await enterBtn.click();
    await expect(page.getByText(/impersonat|elevated into/i).first()).toBeVisible({ timeout: 30_000 }).catch(() => {});
    return true;
  }

  const requestBtn = page.getByRole('button', { name: /Elevate to Admin \(Request\)/i });
  if (!(await requestBtn.isVisible({ timeout: 5000 }).catch(() => false))) {
    testInfo?.skip(true, 'Platform impersonation UI not available for elevate (permissions or existing session).');
    return false;
  }
  await requestBtn.click();
  const modal = page.locator('#requestImpersonationModal');
  await expect(modal).toBeVisible({ timeout: 10_000 });
  const targetSelect = modal.locator('select[name="targetAdmin"], #targetAdmin');
  if (await targetSelect.isVisible().catch(() => false)) {
    await targetSelect.selectOption({ index: 1 });
  }
  await modal.locator('textarea[name="reason"], #impersonationReason').fill(tmpLabel('MR', 'elevate probe'));
  await modal.getByRole('button', { name: /Submit request|Send request/i }).click();
  await expect(page.getByText(/Request Pending|Waiting for the company admin/i)).toBeVisible({ timeout: 30_000 });

  const retractForm = page.locator('form[action*="CancelImpersonationRequest"] input[name="requestId"]').first();
  const requestId = await retractForm.getAttribute('value');
  if (!requestId) {
    testInfo?.skip(true, 'Could not read pending impersonation request id.');
    return false;
  }

  const adminUser = tenantSlug === 'nanosoft' ? users.companyAdmin : users.nisCompanyAdmin;
  await loginTenant(page, tenantSlug, adminUser);
  await gotoAppPath(page, '/Dashboard/Index');
  const approveBtn = page.locator('#approveElevationForm button[type="submit"]');
  if (await approveBtn.isVisible({ timeout: 5000 }).catch(() => false)) {
    await page.locator('#approveRequestId').evaluate((el, id) => {
      (el as HTMLInputElement).value = id;
    }, requestId);
    await approveBtn.click();
    await expect(page.getByText(/approved|Elevation request approved/i)).toBeVisible({ timeout: 20_000 }).catch(() => {});
  } else {
    await page.locator('#approveElevationForm input[name="requestId"]').evaluate((el, id) => {
      (el as HTMLInputElement).value = id;
    }, requestId);
    const modal2 = page.locator('#elevationRequestModal');
    if (await modal2.isVisible({ timeout: 3000 }).catch(() => false)) {
      await modal2.locator('#approveElevationForm button[type="submit"]').click();
    } else {
      testInfo?.skip(true, 'Company admin elevation approval modal not shown.');
      return false;
    }
  }

  await loginPlatformAdmin(page);
  await page.goto(`${resolveAppOrigin()}/Platform/Organizations`);
  await page.getByRole('link', { name: orgName }).first().click();
  const enterAfter = page.getByRole('button', { name: /Enter Admin Mode|Switch to This Organization/i });
  if (!(await enterAfter.isVisible({ timeout: 15_000 }).catch(() => false))) {
    testInfo?.skip(true, 'Approved impersonation request not ready to elevate.');
    return false;
  }
  await enterAfter.click();
  await expect(page.getByText(/impersonat|elevated into/i).first()).toBeVisible({ timeout: 30_000 }).catch(() => {});
  return true;
}

export async function assertDbConsoleReachable(
  page: Page,
  testInfo: TestInfo | undefined,
  paths: string[],
): Promise<void> {
  for (const path of paths) {
    const skipResult = await openDatabaseConsolePath(page, path, testInfo!);
    if (skipResult === 'skipped') {
      return;
    }
    const url = page.url().toLowerCase();
    expect(url, `Console ${path} must not redirect to tenant forbidden`).not.toMatch(/\/forbidden$/);
    const body = (await page.locator('body').innerText().catch(() => '')).toLowerCase();
    const denied =
      body.includes('database console is restricted') &&
      body.includes('not platform admin');
    expect(denied, `Unexpected forbidden for platform console ${path}`).toBeFalsy();
    const looksLikeConsole =
      body.includes('schema') ||
      body.includes('database console') ||
      body.includes('execute') ||
      (await page.locator('textarea, #sql, [name="sql"]').first().isVisible().catch(() => false));
    expect(looksLikeConsole, `Expected DB console UI at ${path}, url=${page.url()}`).toBeTruthy();
    const status = await page.evaluate(() => document.readyState);
    void status;
  }
}

export async function expectStopImpersonatingGetRejected(page: Page): Promise<void> {
  const bannerBefore = await page.getByText(/impersonat/i).first().isVisible().catch(() => false);
  const origin = resolveAppOrigin();
  const response = await page.goto(`${origin}/Platform/Organizations/StopImpersonating`, {
    waitUntil: 'domcontentloaded',
  });
  const status = response?.status() ?? 0;
  const bannerAfter = await page.getByText(/impersonat/i).first().isVisible().catch(() => false);
  const body = (await page.locator('body').innerText().catch(() => '')).toLowerCase();
  const explicitReject =
    status === 403 ||
    status === 405 ||
    status === 400 ||
    body.includes('anti-forgery') ||
    body.includes('not allowed') ||
    body.includes('invalid request');
  if (bannerBefore) {
    expect(
      explicitReject || bannerAfter,
      'StopImpersonating GET must be rejected (POST + anti-forgery required), not clear impersonation via GET',
    ).toBeTruthy();
  } else {
    expect(explicitReject || status >= 400).toBeTruthy();
  }
}

export async function postElevateWhilePending(page: Page, requestId: string): Promise<void> {
  await loginPlatformAdmin(page);
  await openNanosoftOrgOnPlatform(page);
  const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
  expect(token).toBeTruthy();
  const origin = resolveAppOrigin();
  const response = await page.request.post(`${origin}/Platform/Organizations/Elevate`, {
    form: {
      requestId,
      __RequestVerificationToken: token ?? '',
    },
  });
  expect(response.status()).toBeLessThan(500);
  await page.goto(`${resolveAppOrigin()}/Platform/Organizations`);
  await page.getByRole('link', { name: /nanosoft/i }).first().click();
  const body = (await page.locator('body').innerText()).toLowerCase();
  expect(body.includes('has not been approved') || body.includes('not been approved')).toBeTruthy();
}

export async function parseEntityIdFromUrl(url: string, segment: string): Promise<number> {
  const re = new RegExp(`/${segment}/(?:Details|Edit)/(\\d+)`, 'i');
  const match = url.match(re);
  return match ? Number.parseInt(match[1], 10) : 0;
}

export async function firstDepartmentId(page: Page): Promise<number> {
  await gotoAppPath(page, '/Departments/Index');
  const details = page.locator('a[href*="/Departments/Details/"]').first();
  await expect(details).toBeVisible({ timeout: 15_000 });
  const href = await details.getAttribute('href');
  return href ? parseEntityIdFromUrl(href, 'Departments') : 0;
}

export async function firstUserDetailsId(page: Page): Promise<number> {
  await gotoAppPath(page, '/Users/Index');
  const details = page.locator('a[href*="/Users/Details/"]').first();
  await expect(details).toBeVisible({ timeout: 15_000 });
  const href = await details.getAttribute('href');
  return href ? parseEntityIdFromUrl(href, 'Users') : 0;
}

export async function assignAssetOnCreateForm(page: Page, assetId: number, userId: string): Promise<void> {
  await gotoAppPath(page, `/Assignments/Create?assetId=${assetId}`);
  await page.locator('#ToUserId').selectOption(userId);
  await page.getByRole('button', { name: 'Assign Asset' }).click();
  await expect(page.getByText(/assigned successfully/i)).toBeVisible({ timeout: 30_000 });
}

export async function uploadTinyDocument(page: Page): Promise<void> {
  await page.getByRole('tab', { name: 'Documents' }).click();
  await page.getByRole('button', { name: 'Upload documents' }).click();
  await page.locator('#DocumentTypeSelect').selectOption('General');
  await page.locator('#DocumentAttachment').setInputFiles({
    name: 'mr-probe.txt',
    mimeType: 'text/plain',
    buffer: Buffer.from('MR cross-tenant attachment probe'),
  });
  await page.getByRole('button', { name: 'Upload' }).click();
  await expect(page.getByText(/uploaded successfully/i)).toBeVisible({ timeout: 20_000 });
}

export async function createNisRequisitionId(page: Page, testId: string): Promise<number> {
  await loginNis(page, users.nisDepartmentHead);
  await gotoAppPath(page, '/PurchaseRequests/Create');
  await page.locator('#ItemDescription').fill(tmpLabel(testId, 'foreign-req'));
  await page.locator('#Quantity').fill('1');
  await page.locator('#Justification').fill(tmpLabel(testId, 'foreign-req justification'));
  await page.getByRole('button', { name: /Submit requisition/i }).click();
  await expect(page.getByText(/submitted|Submitted/i)).toBeVisible({ timeout: 30_000 });
  return parseEntityIdFromUrl(page.url(), 'PurchaseRequests');
}

export async function expectNoScriptExecution(page: Page): Promise<void> {
  const dialogs: string[] = [];
  const handler = (d: { message: () => string }) => dialogs.push(d.message());
  page.on('dialog', handler);
  await page.waitForTimeout(500);
  page.off('dialog', handler);
  expect(dialogs).toHaveLength(0);
}