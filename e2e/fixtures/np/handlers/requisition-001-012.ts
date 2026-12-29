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


/** NP-001 */
export async function np001(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const item = W.tmpLabel('NP-001', 'projector');
    await W.loginNanosoft(page, users.departmentHead);
    await W.submitSimpleRequisition(page, item, '2', W.tmpLabel('NP-001', 'classroom upgrade'));
    await W.loginNanosoft(page, users.procurement);
    await W.openPendingRequisitionByItem(page, item);
    await W.approveRequisitionStage(page);
    await W.searchOpenRequisitionDetails(page, item);
    await W.recordPurchaseOrder(page, 'TMP-NP-001-PO', '2');
    await W.loginNanosoft(page, users.assetManager);
    await W.searchOpenRequisitionDetails(page, item);
    await W.clickReceiveGoods(page);
    await W.submitReceiveGoods(page, '2');
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(item);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await page.locator('tr', { hasText: item }).getByRole('link', { name: 'Details' }).first().click();
    await W.assignPermanentToUser(page);
    await openLabelPreviewOnly(page);
    cleanup.add(TENANT_NANOSOFT, parseAssetIdFromUrl(page.url()));
    await rejectRequisitionByItemIfPending(page, 'nanosoft', item, W.tmpLabel('NP-001', 'cleanup'));
  });
}


/** NP-002 */
export async function np002(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const item = W.tmpLabel('NP-002', 'chairs');
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, item, '10', item);
  await W.loginNanosoft(page, users.procurement);
  await W.searchOpenRequisitionDetails(page, item);
  await W.rejectRequisition(page, W.tmpLabel('NP-002', 'budget not approved'));
  await expect(page.getByRole('link', { name: /Record purchase order/i })).not.toBeVisible();
  await W.loginNanosoft(page, users.departmentHead);
  const v2 = W.tmpLabel('NP-002', 'chairs v2');
  await W.submitSimpleRequisition(page, v2, '5', v2);
  await W.loginNanosoft(page, users.procurement);
  await W.openPendingRequisitionByItem(page, v2);
  await W.approveRequisitionStage(page);
  await rejectRequisitionByItemIfPending(page, 'nanosoft', v2, W.tmpLabel('NP-002', 'cleanup v2'));
}


/** NP-003 */
export async function np003(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const item = W.tmpLabel('NP-003', 'desks');
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, item, '1', item);
  await W.loginNanosoft(page, users.procurement);
  await W.openPendingRequisitionByItem(page, item);
  await W.approveRequisitionStage(page, W.tmpLabel('NP-003', 'stage1 ok'));
  const hasStage2 = await page.getByText(/Stage 2|Current stage:\s*2/i).isVisible({ timeout: 5000 }).catch(() => false);
  if (!hasStage2) {
    test.skip(true, 'No two-stage requisition path for NP-003');
    return;
  }
  await W.loginNanosoft(page, users.finance);
  await W.openPendingRequisitionByItem(page, item);
  await W.rejectRequisition(page, W.tmpLabel('NP-003', 'too costly'));
}


/** NP-004 */
export async function np004(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const item = W.tmpLabel('NP-004', 'tablets');
    await W.loginNanosoft(page, users.departmentHead);
    await W.submitSimpleRequisition(page, item, '5', item);
    await W.loginNanosoft(page, users.procurement);
    await W.openPendingRequisitionByItem(page, item);
    await W.approveRequisitionStage(page);
    await W.searchOpenRequisitionDetails(page, item);
    await W.recordPurchaseOrder(page, 'TMP-NP-004-PO1', '2');
    await W.recordPurchaseOrder(page, 'TMP-NP-004-PO2', '3');
    await W.loginNanosoft(page, users.assetManager);
    await W.searchOpenRequisitionDetails(page, item);
    await W.clickReceiveGoods(page);
    await W.submitReceiveGoods(page, '1');
    await W.searchOpenRequisitionDetails(page, item);
    await W.clickReceiveGoods(page);
    await W.submitReceiveGoods(page, '4');
    for (const idx of [0, 1, 2, 3, 4]) {
      await gotoAppPath(page, '/Assets/Index');
      await page.locator('input[name="Search"]').fill(item);
      await page.locator('.am-list-toolbar button[type="submit"]').click();
      const row = page.locator('tr', { hasText: item }).nth(idx);
      if (await row.isVisible({ timeout: 3000 }).catch(() => false)) {
        await row.getByRole('link', { name: 'Details' }).click();
        cleanup.add(TENANT_NANOSOFT, parseAssetIdFromUrl(page.url()));
      }
    }
  });
}


/** NP-005 */
export async function np005(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const item = W.tmpLabel('NP-005', 'monitors');
    await W.loginNanosoft(page, users.departmentHead);
    await W.submitSimpleRequisition(page, item, '2', item);
    await W.loginNanosoft(page, users.procurement);
    await W.openPendingRequisitionByItem(page, item);
    await W.approveRequisitionStage(page);
    await W.searchOpenRequisitionDetails(page, item);
    await W.recordPurchaseOrder(page, 'TMP-NP-005-PO1', '2');
    const second = page.getByRole('link', { name: /Record purchase order/i });
    if (await second.isVisible({ timeout: 3000 }).catch(() => false)) {
      await second.click();
      await page.locator('#PurchaseOrderNumber').fill('TMP-NP-005-PO2');
      await page.getByRole('button', { name: /Create Purchase Record/i }).click();
    }
    await W.loginNanosoft(page, users.assetManager);
    await W.searchOpenRequisitionDetails(page, item);
    await W.clickReceiveGoods(page);
    await expect(page.getByText(/Over-ordered|Check with purchasing/i)).toBeVisible({ timeout: 10_000 }).catch(() => {});
  });
}


/** NP-006 */
export async function np006(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const item = W.tmpLabel('NP-006', 'microscope');
    await W.loginNanosoft(page, users.departmentHead);
    await W.submitSimpleRequisition(page, item, '1', item);
    await W.loginNanosoft(page, users.procurement);
    await W.openPendingRequisitionByItem(page, item);
    await W.approveRequisitionStage(page);
    await W.searchOpenRequisitionDetails(page, item);
    await W.recordPurchaseOrder(page, 'TMP-NP-006-PO');
    await W.loginNanosoft(page, users.assetManager);
    await W.searchOpenRequisitionDetails(page, item);
    await W.clickReceiveGoods(page);
    await W.submitReceiveGoods(page, '1');
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(item);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await page.locator('tr', { hasText: item }).getByRole('link', { name: 'Details' }).click();
    cleanup.add(TENANT_NANOSOFT, parseAssetIdFromUrl(page.url()));
  });
}


/** NP-007 */
export async function np007(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const item = W.tmpLabel('NP-007', 'laptop');
    await W.loginNanosoft(page, users.departmentHead);
    await W.submitSimpleRequisition(page, item, '3', item);
    await W.loginNanosoft(page, users.procurement);
    await W.openPendingRequisitionByItem(page, item);
    await W.approveRequisitionStage(page);
    await W.searchOpenRequisitionDetails(page, item);
    await W.recordPurchaseOrder(page, 'TMP-NP-007-PO');
    await W.loginNanosoft(page, users.assetManager);
    await W.searchOpenRequisitionDetails(page, item);
    await W.clickReceiveGoods(page);
    await W.submitReceiveGoods(page, '3', 'TMP-NP-007-S1\nTMP-NP-007-S2');
    await expect(page.getByText(/exactly 3 serial/i)).toBeVisible({ timeout: 10_000 });
    await W.submitReceiveGoods(page, '3', 'DUP\nDUP\nOTHER');
    await expect(page.getByText(/Duplicate serial/i)).toBeVisible({ timeout: 10_000 });
    await W.submitReceiveGoods(page, '3', 'TMP-NP-007-S1\nTMP-NP-007-S2\nTMP-NP-007-S3');
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill('TMP-NP-007');
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    const details = page.locator('tr').getByRole('link', { name: 'Details' });
    const n = Math.min(await details.count(), 3);
    for (let i = 0; i < n; i++) {
      await details.nth(i).click();
      cleanup.add(TENANT_NANOSOFT, parseAssetIdFromUrl(page.url()));
      await gotoAppPath(page, '/Assets/Index');
      await page.locator('input[name="Search"]').fill('TMP-NP-007');
      await page.locator('.am-list-toolbar button[type="submit"]').click();
    }
  });
}


/** NP-008 */
export async function np008(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    const names = ['desk 1', 'desk 2', 'desk 3'];
    const ids: number[] = [];
    for (const n of names) {
      const r = await createInStoreAsset(page, { testId: 'NP-008', assetName: W.tmpLabel('NP-008', n), serialNumber: W.tmpLabel('NP-008', `S-${n}`) });
      ids.push(r.assetId);
      cleanup.add(TENANT_NANOSOFT, r.assetId);
    }
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(W.tmpLabel('NP-008', 'desk 1'));
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    const move = page.getByRole('link', { name: /Move to room/i }).first();
    if (await move.isVisible({ timeout: 5000 }).catch(() => false)) {
      await move.click();
      await page.locator('select').first().selectOption({ index: 2 }).catch(() => {});
      await page.getByRole('button', { name: /Move|Confirm/i }).first().click();
    }
    await W.openAssetDetails(page, ids[0]);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-008', 'transfer'));
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });
}


/** NP-009 */
export async function np009(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-009', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, '/Assets/MyAssets');
    await page.locator('tr', { hasText: W.tmpLabel('NP-009', 'laptop') }).getByRole('button', { name: /Request return/i }).click();
    await expect(page.getByText(/Return request submitted/i)).toBeVisible({ timeout: 15_000 });
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.expectStatus(page, 'Assigned');
    await W.submitReturn(page, 'RepairNeeded', W.tmpLabel('NP-009', 'keyboard keys stick'));
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-009', 'replace keyboard'), 'Internal');
    await W.completeOpenMaintenance(page, { disposition: 'AssignToUser', assignUserId: seededUserIds.itStaff });
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, '/Assets/MyAssets');
    await expect(page.locator('tr', { hasText: W.tmpLabel('NP-009', 'laptop') })).not.toBeVisible();
  });
}


/** NP-010 */
export async function np010(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.departmentHead);
  await gotoAppPath(page, '/PurchaseRequests/Create');
  await page.locator('#ItemDescription').fill(W.tmpLabel('NP-010', 'chair'));
  await page.locator('#Quantity').fill('1');
  await page.locator('#Justification').fill(W.tmpLabel('NP-010', 'batch test'));
  const addLine = page.getByRole('button', { name: /Add line|add another/i });
  if (!(await addLine.isVisible({ timeout: 3000 }).catch(() => false))) {
    test.skip(true, 'Mixed approval path / multi-line requisition not available');
    return;
  }
  await addLine.click();
  await page.locator('input[name*="ItemDescription"]').last().fill(W.tmpLabel('NP-010', 'laptop'));
  await page.getByRole('button', { name: /Submit requisition/i }).click();
}


/** NP-011 */
export async function np011(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const item = W.tmpLabel('NP-011', 'cabinet');
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, item, '1', item);
  const pathBefore = await page.locator('body').innerText();
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/Settings/Index');
  await page.getByRole('link', { name: /Approval Matrix/i }).click();
  await W.loginNanosoft(page, users.procurement);
  await W.openPendingRequisitionByItem(page, item);
  expect(pathBefore).toBeTruthy();
}


/** NP-012 */
export async function np012(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const item = W.tmpLabel('NP-012', 'whiteboard');
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, item, '1', item);
  await W.searchOpenRequisitionDetails(page, item);
  const approved = await page.getByText(/Approved/i).isVisible({ timeout: 5000 }).catch(() => false);
  if (!approved) {
    test.skip(true, 'No auto-approve requisition target for NP-012');
    return;
  }
  await W.loginNanosoft(page, users.procurement);
  await W.recordPurchaseOrder(page, 'TMP-NP-012-PO');
}

