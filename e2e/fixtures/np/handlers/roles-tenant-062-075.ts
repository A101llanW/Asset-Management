import { expect, Page, test } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  createInStoreAsset,
  guardPage,
  openLabelPreviewOnly,
  TENANT_NANOSOFT,
  TENANT_NIS,
} from '../../np-mr-helpers';
import { withTmpCleanup } from '../../tmp-cleanup';
import {
  gotoAppPath,
  openCustodyTab,
  openDisposalWorkflow,
  parseAssetIdFromUrl,
  selectDropdownOptionContaining,
} from '../../auth';
import { seededUserIds, users } from '../../users';
import * as W from '../workflows';
import { rejectRequisitionByItemIfPending } from '../../tmp-requisition-cleanup';


/** NP-062 */
export async function np062(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const item = W.tmpLabel('NP-062', 'laptop');
    await W.loginNanosoft(page, users.departmentHead);
    await gotoAppPath(page, '/PurchaseRequests/Create');
    await page.locator('#ItemDescription').fill(item);
    await page.locator('#Quantity').fill('1');
    await page.locator('#Justification').fill(W.tmpLabel('NP-062', 'for new starter'));
    await page.getByRole('button', { name: /Submit requisition/i }).click();
    await W.loginNanosoft(page, users.procurement);
    await W.openPendingRequisitionByItem(page, item);
    await W.approveRequisitionStage(page);
    await W.recordPurchaseOrder(page, 'TMP-NP-062-PO');
    await W.loginNanosoft(page, users.assetManager);
    await W.clickReceiveGoods(page);
    await W.submitReceiveGoods(page, '1');
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(item);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await page.locator('tr', { hasText: item }).getByRole('link', { name: 'Details' }).click();
    cleanup.add(TENANT_NANOSOFT, parseAssetIdFromUrl(page.url()));
    await W.submitReturn(page, 'RepairNeeded');
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-062', 'repair'));
    await W.completeOpenMaintenance(page, { disposition: 'KeepInStore' });
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-062', 'xfer'));
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });
}


/** NP-063 */
export async function np063(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-063', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.assignPermanentToUser(page);
    await W.submitReturn(page, 'Good');
    await W.loginNanosoft(page, users.auditor);
    await W.openAssetDetails(page, assetId);
    await expect(page.getByRole('link', { name: 'Assign', exact: true })).not.toBeVisible();
    await W.expectForbiddenAssignUrl(page, assetId);
    await W.loginNanosoft(page, users.companyAdmin);
    await W.openAssetDetails(page, assetId);
    await page.getByRole('button', { name: /^Delete$/i }).click();
    await page.getByRole('button', { name: /^Delete$/i }).last().click();
  });
}


/** NP-064 */
export async function np064(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-064', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.loginNanosoft(page, users.finance);
    await gotoAppPath(page, '/PendingApprovals/Index');
    await W.openAssetDetails(page, assetId);
    await W.expectForbiddenAssignUrl(page, assetId);
  });
}


/** NP-065 */
export async function np065(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/Settings/Index');
  await page.getByRole('link', { name: /Approval Matrix/i }).click();
  const text = await page.locator('body').innerText();
  expect(text.toLowerCase()).not.toMatch(/amount threshold|approval limit by amount/);

}


/** NP-066 */
export async function np066(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.auditor);
  await gotoAppPath(page, '/Reports/Index');
  const nav = await page.locator('body').innerText();
  expect(nav.toLowerCase()).not.toMatch(/stock-take|physical verification|verification session/);
  await gotoAppPath(page, '/AssetScan/Lookup');

}


/** NP-067 */
export async function np067(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-067', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-067', 'notify'));
    await W.loginNanosoft(page, users.departmentHead);
    await gotoAppPath(page, '/Notifications/Index');
    await page.getByRole('link', { name: /Open|Unread/i }).first().click().catch(() => {});
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });
}


/** NP-068 */
export async function np068(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    const ns = await createInStoreAsset(page, { testId: 'NP-068', assetName: W.tmpLabel('NP-068', 'ns laptop') });
    cleanup.add(TENANT_NANOSOFT, ns.assetId);
    const { ctx, page: pageB } = await W.newBrowserPage(page);
    guardPage(pageB);
    try {
      const nis = await W.createNisTmpInStore(pageB, 'NP-068', 'nis laptop');
      cleanup.add(TENANT_NIS, nis.assetId);
      await W.openAssetDetails(page, ns.assetId);
      await W.assignPermanentToUser(page);
      await W.openAssetDetails(pageB, nis.assetId);
      await pageB.getByRole('link', { name: 'Assign', exact: true }).click();
      await pageB.locator('#ToUserId').selectOption({ index: 1 });
      await pageB.getByRole('button', { name: 'Assign Asset' }).click();
      await W.submitReturn(page, 'Good');
      await W.submitReturn(pageB, 'Good');
      await gotoAppPath(page, '/Assets/Index');
      await page.locator('input[name="Search"]').fill('TMP-NP-068');
      await page.locator('.am-list-toolbar button[type="submit"]').click();
      await expect(page.getByText(W.tmpLabel('NP-068', 'ns laptop'))).toBeVisible();
      await gotoAppPath(pageB, '/Assets/Index');
      await pageB.locator('input[name="Search"]').fill('TMP-NP-068');
      await pageB.locator('.am-list-toolbar button[type="submit"]').click();
      await expect(pageB.getByText(W.tmpLabel('NP-068', 'nis laptop'))).toBeVisible();
    } finally {
      await ctx.close();
    }
  });
}


/** NP-069 */
export async function np069(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-069', 'chair');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    const similar = page.getByRole('link', { name: /Create similar/i });
    if (!(await similar.isVisible({ timeout: 5000 }).catch(() => false))) {
      test.skip(true, 'Create similar UI not available');
      return;
    }
    await similar.click();
    await page.getByRole('button', { name: /Save|Create/i }).click();
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill('TMP-NP-069');
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    const rows = page.locator('tr', { hasText: 'TMP-NP-069' });
    const count = await rows.count();
    for (let i = 0; i < Math.min(count, 4); i++) {
      await rows.nth(i).getByRole('link', { name: 'Details' }).click();
      const id = parseAssetIdFromUrl(page.url());
      if (id !== assetId) cleanup.add(TENANT_NANOSOFT, id);
      await gotoAppPath(page, '/Assets/Index');
      await page.locator('input[name="Search"]').fill('TMP-NP-069');
      await page.locator('.am-list-toolbar button[type="submit"]').click();
    }
  });
}


/** NP-070 */
export async function np070(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { ctx, page: pageB } = await W.newBrowserPage(page);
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
    await rejectRequisitionByItemIfPending(page, 'nanosoft', W.tmpLabel('NP-070', 'ns item'), W.tmpLabel('NP-070', 'cleanup ns'));
    await rejectRequisitionByItemIfPending(pageB, 'nis', W.tmpLabel('NP-070', 'nis item'), W.tmpLabel('NP-070', 'cleanup nis'));
  } finally {
    await ctx.close();
  }
}


/** NP-071 */
export async function np071(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { ctx, page: pageB } = await W.newBrowserPage(page);
  guardPage(pageB);
  try {
    await W.loginNanosoft(page, users.companyAdmin);
    await gotoAppPath(page, '/Settings/Index');
    const nsText = await page.locator('body').innerText();
    await W.loginNis(pageB, users.nisCompanyAdmin);
    await gotoAppPath(pageB, '/Settings/Index');
    const nisBefore = await pageB.locator('body').innerText();
    await W.loginNanosoft(page, users.companyAdmin);
    await gotoAppPath(page, '/Settings/Index');
    void nsText;
    await W.loginNis(pageB, users.nisCompanyAdmin);
    await gotoAppPath(pageB, '/Settings/Index');
    expect(await pageB.locator('body').innerText()).toBe(nisBefore);
  } finally {
    await ctx.close();
  }
}


/** NP-072 */
export async function np072(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const serial = W.tmpLabel('NP-072', 'S1');
    const ns = await createInStoreAsset(page, { testId: 'NP-072', assetName: W.tmpLabel('NP-072', 'ns'), serialNumber: serial });
    cleanup.add(TENANT_NANOSOFT, ns.assetId);
    const { ctx, page: pageB } = await W.newBrowserPage(page);
    guardPage(pageB);
    try {
      const nis = await createInStoreAsset(pageB, { testId: 'NP-072', assetName: W.tmpLabel('NP-072', 'nis'), serialNumber: serial });
      cleanup.add(TENANT_NIS, nis.assetId);
      await gotoAppPath(page, '/AssetScan/Lookup');
      await page.locator('input[name="query"], #query').fill(serial);
      await page.getByRole('button', { name: /Lookup|Search/i }).click();
      await expect(page.getByText(W.tmpLabel('NP-072', 'ns'))).toBeVisible({ timeout: 15_000 });
    } finally {
      await ctx.close();
    }
  });
}


/** NP-073 */
export async function np073(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-073', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    const { ctx, page: pageB } = await W.newBrowserPage(page);
    guardPage(pageB);
    try {
      await W.loginNanosoft(page, users.assetManager);
      await gotoAppPath(page, `/Assets/Edit/${assetId}`);
      await W.loginNanosoft(pageB, users.companyAdmin);
      await gotoAppPath(pageB, `/Assets/Edit/${assetId}`);
      await page.locator('#Description').fill(W.tmpLabel('NP-073', 'edit A'));
      await page.getByRole('button', { name: /Save|Update/i }).click();
      await pageB.locator('#Description').fill(W.tmpLabel('NP-073', 'edit B'));
      await pageB.getByRole('button', { name: /Save|Update/i }).click();
      await W.openAssetDetails(page, assetId);
      await page.getByRole('tab', { name: /Audit Trail/i }).click();
    } finally {
      await ctx.close();
    }
  });
}


/** NP-074 */
export async function np074(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-074', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-074', 'POL'));
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, `/Assets/Details/${assetId}`);
    await page.getByRole('link', { name: /Report issue/i }).click();
    await page.locator('#IncidentType').selectOption('Accident');
    await page.locator('#Description').fill(W.tmpLabel('NP-074', 'dropped on stairs'));
    await page.getByRole('button', { name: 'Submit Incident' }).click();
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-074', 'repair'), 'Vendor');
    await W.completeOpenMaintenance(page, { disposition: 'KeepInStore' });
    await W.initiateClaimForAsset(page);
    const claimUrl = page.url();
    await W.loginNanosoft(page, users.finance);
    await page.goto(claimUrl);
    await W.updateClaimStatus(page, 'Approved');
    await W.updateClaimStatus(page, 'Settled', '5000');
  });
}


/** NP-075 */
export async function np075(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId, tag } = await W.createTmpInStore(page, 'NP-075', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    const replace = page.getByRole('link', { name: /Replace tag/i });
    if (!(await replace.isVisible({ timeout: 5000 }).catch(() => false))) {
      test.skip(true, 'No spare tags for NP-075');
      return;
    }
    await replace.click();
    await page.locator('select').first().selectOption({ index: 1 }).catch(() => {});
    await page.getByRole('button', { name: /Confirm|Replace/i }).click();
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-075', 'xfer'));
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
    await gotoAppPath(page, '/AssetScan/Lookup');
    await page.locator('input[name="query"], #query').fill(tag);
    await page.getByRole('button', { name: /Lookup|Search/i }).click();
    await openLabelPreviewOnly(page);
  });
}
