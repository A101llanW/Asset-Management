import { expect, Page } from '@playwright/test';
import { gotoAppPath, loginTenant, parseAssetIdFromUrl } from '../auth';
import {
  createInStoreAsset,
  expectNotFoundOrForbidden,
  expectOwnTenantRedirect,
  gotoNanosoft,
  gotoNis,
  guardPage,
  loginNanosoft,
  loginNis,
  openDatabaseConsolePath,
  TENANT_NANOSOFT,
  TENANT_NIS,
  tmpLabel,
  archiveAssetOnDetails,
} from '../np-mr-helpers';
import { resolveAppOrigin } from '../app-url';
import { users } from '../users';

export async function createNisProbeAsset(page: Page, testId: string): Promise<number> {
  await loginNis(page, users.nisAssetManager);
  const { assetId } = await createInStoreAsset(page, {
    testId,
    assetName: tmpLabel(testId, 'probe'),
  });
  return assetId;
}

export async function createNanosoftProbeAsset(page: Page, testId: string): Promise<number> {
  await loginNanosoft(page, users.assetManager);
  const { assetId } = await createInStoreAsset(page, {
    testId,
    assetName: tmpLabel(testId, 'probe'),
  });
  return assetId;
}

export async function expectForbiddenPage(page: Page): Promise<void> {
  const body = (await page.locator('body').innerText().catch(() => '')).toLowerCase();
  expect(
    body.includes('forbidden') ||
      body.includes('not authorized') ||
      body.includes('do not have permission') ||
      page.url().includes('/Account/Login'),
  ).toBeTruthy();
}

export async function openTenantPath(page: Page, tenant: string, path: string): Promise<void> {
  guardPage(page);
  const origin = resolveAppOrigin();
  const normalized = path.startsWith('/') ? path : `/${path}`;
  await page.goto(`${origin}/${tenant}${normalized}`);
}

export async function loginPlatformRoot(page: Page): Promise<void> {
  guardPage(page);
  const origin = resolveAppOrigin();
  await page.goto(`${origin}/Account/Login`);
  await page.getByLabel('Email').fill(users.platformAdmin.email);
  await page.getByLabel('Password').fill(users.platformAdmin.password);
  await page.getByRole('button', { name: 'Login' }).click();
}

export async function tryDbConsole(
  page: Page,
  path: string,
  testInfo: import('@playwright/test').TestInfo | undefined,
): Promise<'ok' | 'skipped'> {
  return openDatabaseConsolePath(page, path, testInfo!);
}

export async function createTmpInStore(
  page: Page,
  testId: string,
  suffix: string,
): Promise<{ assetId: number; tag: string }> {
  await loginNanosoft(page, users.assetManager);
  return createInStoreAsset(page, {
    testId,
    assetName: tmpLabel(testId, suffix),
  });
}

export async function openAssetDetails(page: Page, assetId: number): Promise<void> {
  await gotoAppPath(page, `/Assets/Details/${assetId}`);
}

export {
  assignPermanentToUser,
  submitReturn,
  submitSimpleRequisition,
  newBrowserPage,
  expectStatus,
  reportIncident,
  submitDisposalScrap,
  approvePendingTransferIfShown,
  submitTransferToUser,
  staffAssetRequest,
  openCustodyTab,
  createMaintenanceTicket,
  submitTmpRequisitionThroughPo,
  searchOpenRequisitionDetails,
  clickReceiveGoods,
  submitReceiveGoods,
  recordPurchaseOrder,
  openPendingRequisitionByItem,
  approveRequisitionStage,
  replaceAssetTagWithFirstSpare,
} from '../np/workflows';

export {
  loginNanosoft,
  loginNis,
  loginTenant,
  gotoAppPath,
  expectNotFoundOrForbidden,
  expectOwnTenantRedirect,
  gotoNanosoft,
  gotoNis,
  parseAssetIdFromUrl,
  TENANT_NANOSOFT,
  TENANT_NIS,
  users,
  tmpLabel,
  archiveAssetOnDetails,
};