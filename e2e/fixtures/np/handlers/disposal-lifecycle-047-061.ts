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


/** NP-047 */
export async function np047(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-047', 'printer');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.submitDisposalScrap(page, W.tmpLabel('NP-047', 'broken'));
    await W.loginNanosoft(page, users.companyAdmin);
    await W.openAssetDetails(page, assetId);
    await W.rejectDisposal(page, W.tmpLabel('NP-047', 'still usable'));
    await W.loginNanosoft(page, users.assetManager);
    await W.submitDisposalScrap(page, W.tmpLabel('NP-047', 'broken v2'));
    await W.loginNanosoft(page, users.companyAdmin);
    await W.approveDisposalIfShown(page);
  });
}


/** NP-048 */
export async function np048(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const ids: number[] = [];
    for (const n of [1, 2, 3]) {
      const { assetId } = await W.createTmpInStore(page, 'NP-048', `chair ${n}`);
      ids.push(assetId);
      if (n > 1) cleanup.add(TENANT_NANOSOFT, assetId);
    }
    await gotoAppPath(page, '/Assets/Index');
    for (const id of ids) {
      await page.locator(`input[type="checkbox"][value="${id}"]`).check().catch(() => {});
    }
    await page.getByRole('button', { name: /Move to room/i }).click().catch(() => {});
    await W.openAssetDetails(page, ids[0]);
    await W.assignDepartmentPool(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-048', 'chair1'));
    await W.approvePendingTransferIfShown(page);
    await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-048', 'damaged'));
    await W.submitDisposalScrap(page, W.tmpLabel('NP-048', 'scrap'));
    await W.loginNanosoft(page, users.companyAdmin);
    await W.approveDisposalIfShown(page);
  });
}


/** NP-049 */
export async function np049(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-049', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-049', 'xfer'));
    await openDisposalWorkflow(page);
    await page.getByRole('button', { name: /Submit disposal/i }).click();
    await expect(page.getByText(/another approval workflow/i)).toBeVisible({ timeout: 10_000 });
    await W.rejectPendingTransfer(page, W.tmpLabel('NP-049', 'cancel xfer'));
    await W.submitDisposalScrap(page, W.tmpLabel('NP-049', 'dispose'));
    await W.submitReturn(page, 'Good');
  });
}


/** NP-050 */
export async function np050(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { assetId } = await W.createTmpInStore(page, 'NP-050', 'chair');
  await W.loginNanosoft(page, users.companyAdmin);
  await W.openAssetDetails(page, assetId);
  await page.getByRole('link', { name: 'Retire' }).click();
  await page.getByRole('button', { name: 'Retire' }).click();
  await expect(page.getByText(/reason|required/i)).toBeVisible({ timeout: 10_000 });
  await page.locator('select[name="reason"], #RetireReason').selectOption({ index: 1 }).catch(() => {});
  await page.locator('input[type="checkbox"]').check();
  await page.getByRole('button', { name: 'Retire' }).last().click();
  await gotoAppPath(page, '/RetiredAssets/Index');
  await page.locator('input[name="Search"]').fill(W.tmpLabel('NP-050', 'chair'));
  await page.getByRole('button', { name: /Apply|Search/i }).click();

}


/** NP-051 */
export async function np051(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-051', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-051', 'xfer'));
    await W.approvePendingTransferIfShown(page);
    await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-051', 'damage'));
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-051', 'repair'));
    await W.completeOpenMaintenance(page, { disposition: 'ReturnToPreviousOwner' });
    await W.submitReturn(page, 'Good');
  });
}


/** NP-052 */
export async function np052(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/Assets/Index');
  await gotoAppPath(page, '/RetiredAssets/Index');
  const body = (await page.locator('body').innerText()).toLowerCase();
  expect(body.includes('restore') || body.includes('unarchive')).toBeFalsy();
  await gotoAppPath(page, '/Settings/Index');
  expect((await page.locator('body').innerText()).toLowerCase()).not.toMatch(/unarchive|restore archived/);

}


/** NP-053 */
export async function np053(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-053', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-053', 'to B'));
    await W.loginNanosoft(page, users.departmentHead);
    await W.approvePendingTransferIfShown(page);
    await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-053', 'damage'));
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-053', 'repair'));
    await W.completeOpenMaintenance(page, { disposition: 'KeepInStore' });
    await W.assignPermanentToUser(page);
    await page.getByRole('link', { name: 'Return', exact: true }).first().click();
    await page.locator('#ReturnCondition').fill('Damaged');
    await page.getByRole('button', { name: 'Submit Return' }).click();
    await W.submitDisposalScrap(page, W.tmpLabel('NP-053', 'write-off'));
    await W.loginNanosoft(page, users.companyAdmin);
    await W.approveDisposalIfShown(page);
  });
}


/** NP-054 */
export async function np054(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const item = W.tmpLabel('NP-054', 'projector');
    await W.loginNanosoft(page, users.departmentHead);
    await W.submitSimpleRequisition(page, item, '1', item);
    await W.loginNanosoft(page, users.procurement);
    await W.openPendingRequisitionByItem(page, item);
    await W.approveRequisitionStage(page);
    await W.searchOpenRequisitionDetails(page, item);
    await W.recordPurchaseOrder(page, 'TMP-NP-054-PO');
    await W.loginNanosoft(page, users.assetManager);
    await W.searchOpenRequisitionDetails(page, item);
    await W.clickReceiveGoods(page);
    await W.submitReceiveGoods(page, '1');
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(item);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await page.locator('tr', { hasText: item }).getByRole('link', { name: 'Details' }).click();
    const assetId = parseAssetIdFromUrl(page.url());
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.assignDepartmentPool(page);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-054', 'POL'));
    await W.reportIncident(page, 'Water damage', W.tmpLabel('NP-054', 'water'));
    await W.initiateClaimForAsset(page);
  });
}


/** NP-055 */
export async function np055(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-055', 'camera');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.assignTemporaryToUser(page, '2026-12-30');
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-055', 'loan xfer'));
    await W.approvePendingTransferIfShown(page);
    await page.getByRole('link', { name: 'Return', exact: true }).first().click();
    await page.locator('#ReturnCondition').fill('Fair');
    await page.getByRole('button', { name: 'Submit Return' }).click();
  });
}


/** NP-056 */
export async function np056(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { assetId } = await W.createTmpInStore(page, 'NP-056', 'headset');
  await W.staffAssetRequest(page, W.tmpLabel('NP-056', 'headset'), W.tmpLabel('NP-056', 'need'));
  await W.loginNanosoft(page, users.assetManager);
  await W.openLatestAssetRequestDetails(page, W.tmpLabel('NP-056', 'need'));
  await page.getByRole('button', { name: 'Approve request' }).click();
  await W.fulfillAssetRequestAssign(page, W.tmpLabel('NP-056', 'headset'));
  await W.openAssetDetails(page, assetId);
  await W.submitReturn(page, 'Good');
  await page.getByRole('link', { name: 'Assign', exact: true }).click();
  await page.locator('#ToUserId').selectOption(seededUserIds.itStaff);
  await page.getByRole('button', { name: 'Assign Asset' }).click();
  await W.submitReturn(page, 'Good');
  await W.loginNanosoft(page, users.companyAdmin);
  await W.openAssetDetails(page, assetId);
  await page.getByRole('link', { name: 'Retire' }).click().catch(() => {});

}


/** NP-057 */
export async function np057(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-057', 'monitor');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.reportIncident(page, 'Misuse', W.tmpLabel('NP-057', 'misuse'));
    await gotoAppPath(page, '/Incidents/Index');
    await page.locator('tr').first().getByRole('link', { name: 'Details' }).click();
    await page.locator('select[name="resolutionStatus"]').selectOption('Closed').catch(() => {});
    await page.getByRole('button', { name: /Update status/i }).click();
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.submitReturn(page, 'Good');
  });
}


/** NP-058 */
export async function np058(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-058', 'printer');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.reportIncident(page, 'Fire damage', W.tmpLabel('NP-058', 'fire'));
    await gotoAppPath(page, '/Incidents/Index');
    await page.locator('tr').first().getByRole('link', { name: 'Details' }).click();
    await page.locator('select[name="resolutionStatus"]').selectOption('Written off').catch(() => {});
    await page.getByRole('button', { name: /Update status/i }).click();
    await W.openAssetDetails(page, assetId);
    await expect(page.getByRole('status').getByText(/Retired|Damaged/i)).toBeVisible({ timeout: 15_000 });
  });
}


/** NP-059 */
export async function np059(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.staffAssetRequest(page, W.tmpLabel('NP-059', 'laptop'), W.tmpLabel('NP-059', 'want laptop'));
    await W.loginNanosoft(page, users.assetManager);
    await W.openLatestAssetRequestDetails(page, W.tmpLabel('NP-059', 'want laptop'));
    await page.locator('textarea[name="RejectionReason"]').fill(W.tmpLabel('NP-059', 'no'));
    await page.getByRole('button', { name: 'Reject request' }).click();
    const item = W.tmpLabel('NP-059', 'laptop');
    await W.loginNanosoft(page, users.departmentHead);
    await W.submitSimpleRequisition(page, item, '1', item);
    await W.loginNanosoft(page, users.procurement);
    await W.openPendingRequisitionByItem(page, item);
    await W.approveRequisitionStage(page);
    await W.searchOpenRequisitionDetails(page, item);
    await W.recordPurchaseOrder(page, 'TMP-NP-059-PO');
    await W.loginNanosoft(page, users.assetManager);
    await W.clickReceiveGoods(page);
    await W.submitReceiveGoods(page, '1');
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(item);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await page.locator('tr', { hasText: item }).getByRole('link', { name: 'Details' }).click();
    const assetId = parseAssetIdFromUrl(page.url());
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-059', 'xfer'));
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });
}


/** NP-060 */
export async function np060(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-060', 'laptop');
  await W.openAssetDetails(page, assetId);
  await W.createMaintenanceTicket(page, W.tmpLabel('NP-060', 'ticket'));
  await W.completeOpenMaintenance(page, { disposition: 'AssignToUser', assignUserId: seededUserIds.staff });
  await W.submitDisposalScrap(page, W.tmpLabel('NP-060', 'dispose'));
  await W.loginNanosoft(page, users.companyAdmin);
  await W.rejectDisposal(page, W.tmpLabel('NP-060', 'reject'));
  await W.loginNanosoft(page, users.assetManager);
  await W.submitReturn(page, 'Good');
  await W.loginNanosoft(page, users.companyAdmin);
  await W.openAssetDetails(page, assetId);
  await page.getByRole('button', { name: /^Delete$/i }).click();
  await page.getByRole('button', { name: /^Delete$/i }).last().click();

}


/** NP-061 */
export async function np061(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-061', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-061', 'to B'));
    await W.approvePendingTransferIfShown(page);
    await W.submitTransferToUser(page, 'Information Technology', seededUserIds.itStaff, W.tmpLabel('NP-061', 'to C fail'));
    await W.loginNanosoft(page, users.departmentHead);
    await W.rejectPendingTransfer(page, W.tmpLabel('NP-061', 'reject C'));
    await W.loginNanosoft(page, users.assetManager);
    await W.submitTransferToUser(page, 'Information Technology', seededUserIds.itStaff, W.tmpLabel('NP-061', 'to C ok'));
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });
}

