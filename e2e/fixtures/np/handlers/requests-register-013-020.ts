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


/** NP-013 */
export async function np013(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    const { assetId } = await createInStoreAsset(page, { testId: 'NP-013', assetName: W.tmpLabel('NP-013', 'headset') });
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.staffAssetRequest(page, W.tmpLabel('NP-013', 'headset'), W.tmpLabel('NP-013', 'need headset'));
    await W.loginNanosoft(page, users.assetManager);
    await W.openLatestAssetRequestDetails(page, W.tmpLabel('NP-013', 'need headset'));
    await page.getByRole('button', { name: 'Reject request' }).click();
    await expect(page.getByText(/Rejection notes are required/i)).toBeVisible();
    await page.locator('textarea[name="RejectionReason"], #RejectionReason').fill(W.tmpLabel('NP-013', 'not for this role'));
    await page.getByRole('button', { name: 'Reject request' }).click();
    await W.loginNanosoft(page, users.staff);
    await W.staffAssetRequest(page, W.tmpLabel('NP-013', 'headset'), W.tmpLabel('NP-013', 'second try'));
    await W.loginNanosoft(page, users.assetManager);
    await W.openLatestAssetRequestDetails(page, W.tmpLabel('NP-013', 'second try'));
    await page.getByRole('button', { name: 'Approve request' }).click();
    await W.fulfillAssetRequestAssign(page, W.tmpLabel('NP-013', 'headset'));
    await W.submitReturn(page, 'Good');
  });
}


/** NP-014 */
export async function np014(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, '/AssetRequests/Create');
    await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
    await page.locator('#Justification').fill(W.tmpLabel('NP-014', 'camera'));
    await page.getByRole('button', { name: /Submit request/i }).click();
    await W.loginNanosoft(page, users.assetManager);
    await W.openLatestAssetRequestDetails(page, W.tmpLabel('NP-014', 'camera'));
    await page.getByRole('button', { name: 'Approve request' }).click();
    const pr = page.getByRole('link', { name: /Create purchase requisition/i });
    await expect(pr).toBeVisible({ timeout: 10_000 });
    await pr.click();
    await page.locator('#ItemDescription').fill(W.tmpLabel('NP-014', 'camera'));
    await page.getByRole('button', { name: /Submit requisition/i }).click();
  });
}


/** NP-015 */
export async function np015(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-015', 'fan');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, '/AssetRequests/Create');
    await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
    await page.locator('#Justification').fill(W.tmpLabel('NP-015', 'room fan'));
    await page.getByRole('button', { name: /Submit request/i }).click();
    await W.loginNanosoft(page, users.assetManager);
    await W.openLatestAssetRequestDetails(page, W.tmpLabel('NP-015', 'room fan'));
    await page.getByRole('button', { name: 'Approve request' }).click();
    await selectDropdownOptionContaining(page, 'AssetId', W.tmpLabel('NP-015', 'fan'));
    await page.getByRole('button', { name: /room|pool|fulfil/i }).click().catch(() => {});
    await W.openAssetDetails(page, assetId);
    await W.submitReturn(page, 'Good');
  });
}


/** NP-016 */
export async function np016(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-016', 'keyboard');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.staffAssetRequest(page, W.tmpLabel('NP-016', 'keyboard'), W.tmpLabel('NP-016', 'need keyboard'));
    await W.loginNanosoft(page, users.assetManager);
    await W.openLatestAssetRequestDetails(page, W.tmpLabel('NP-016', 'need keyboard'));
    await page.getByRole('button', { name: 'Approve request' }).click();
    await page.getByLabel(/Receive into store/i).check().catch(() => {});
    await page.getByRole('button', { name: /fulfil|fulfill/i }).click();
    await W.openAssetDetails(page, assetId);
    await W.expectStatus(page, 'InStore');
  });
}


/** NP-017 */
export async function np017(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    const { assetId } = await createInStoreAsset(page, { testId: 'NP-017', assetName: W.tmpLabel('NP-017', 'laptop'), serialNumber: W.tmpLabel('NP-017', 'S1') });
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.expectStatus(page, 'InStore');
    await openLabelPreviewOnly(page);
    await W.assignPermanentToUser(page);
    await openCustodyTab(page);
    await expect(page.getByText(/Assigned/i)).toBeVisible();
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, '/Assets/MyAssets');
    await expect(page.getByText(W.tmpLabel('NP-017', 'laptop'))).toBeVisible({ timeout: 15_000 });
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.submitReturn(page, 'Good');
  });
}


/** NP-018 */
export async function np018(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-018', 'camera');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignTemporaryToUser(page, '2026-12-30');
    await gotoAppPath(page, '/Assignments/Index');
    await expect(page.getByText(W.tmpLabel('NP-018', 'camera'))).toBeVisible({ timeout: 15_000 });
    await W.openAssetDetails(page, assetId);
    await W.submitReturn(page, 'Good');
    await W.expectStatus(page, 'Returned');
  });
}


/** NP-019 */
export async function np019(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-019', 'projector');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignDepartmentPool(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-019', 'pool to person'));
    await W.approvePendingTransferIfShown(page);
    await W.expectStatus(page, 'Assigned');
    await W.submitReturn(page, 'Good');
  });
}


/** NP-020 */
export async function np020(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-020', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-020', 'pending'));
    await W.expectStatus(page, 'AwaitingApproval');
    await W.expectForbiddenAssignUrl(page, assetId);
    await W.loginNanosoft(page, users.departmentHead);
    await W.openAssetDetails(page, assetId);
    await W.rejectPendingTransfer(page, W.tmpLabel('NP-020', 'reject'));
    await W.expectStatus(page, 'Assigned');
    await W.submitReturn(page, 'Good');
  });
}

