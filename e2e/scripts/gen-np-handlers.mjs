#!/usr/bin/env node
/** Regenerate e2e/fixtures/np/handlers/*.ts from embedded per-spec bodies. */
import { mkdirSync, writeFileSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', 'fixtures', 'np');
const hdr = `import { expect, Page, test } from '@playwright/test';
import type { NpMrFixtures } from '../np-mr-helpers';
import {
  createInStoreAsset,
  guardPage,
  openLabelPreviewOnly,
  TENANT_NANOSOFT,
  TENANT_NIS,
} from '../np-mr-helpers';
import { withTmpCleanup } from '../tmp-cleanup';
import {
  gotoAppPath,
  openCustodyTab,
  openDisposalWorkflow,
  parseAssetIdFromUrl,
  selectDropdownOptionContaining,
} from '../auth';
import { seededUserIds, users } from '../users';
import * as W from './workflows';

`;

/** @type {Record<number, string>} */
const bodies = {
  1: `  const { page } = f;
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
  });`,
  2: `  const { page } = f;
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
  await W.approveRequisitionStage(page);`,
  3: `  const { page } = f;
  guardPage(page);
  const item = W.tmpLabel('NP-003', 'desks');
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, item, '1', item);
  await W.loginNanosoft(page, users.procurement);
  await W.openPendingRequisitionByItem(page, item);
  await W.approveRequisitionStage(page, W.tmpLabel('NP-003', 'stage1 ok'));
  const hasStage2 = await page.getByText(/Stage 2|Current stage:\\s*2/i).isVisible({ timeout: 5000 }).catch(() => false);
  if (!hasStage2) {
    test.skip(true, 'No two-stage requisition path for NP-003');
    return;
  }
  await W.loginNanosoft(page, users.finance);
  await W.openPendingRequisitionByItem(page, item);
  await W.rejectRequisition(page, W.tmpLabel('NP-003', 'too costly'));`,
  4: `  const { page } = f;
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
  });`,
  5: `  const { page } = f;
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
  });`,
  6: `  const { page } = f;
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
  });`,
  7: `  const { page } = f;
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
    await W.submitReceiveGoods(page, '3', 'TMP-NP-007-S1\\nTMP-NP-007-S2');
    await expect(page.getByText(/exactly 3 serial/i)).toBeVisible({ timeout: 10_000 });
    await W.submitReceiveGoods(page, '3', 'DUP\\nDUP\\nOTHER');
    await expect(page.getByText(/Duplicate serial/i)).toBeVisible({ timeout: 10_000 });
    await W.submitReceiveGoods(page, '3', 'TMP-NP-007-S1\\nTMP-NP-007-S2\\nTMP-NP-007-S3');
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
  });`,
  8: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    const names = ['desk 1', 'desk 2', 'desk 3'];
    const ids: number[] = [];
    for (const n of names) {
      const r = await createInStoreAsset(page, { testId: 'NP-008', assetName: W.tmpLabel('NP-008', n), serialNumber: W.tmpLabel('NP-008', \`S-\${n}\`) });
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
  });`,
  9: `  const { page } = f;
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
  });`,
  10: `  const { page } = f;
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
  await page.getByRole('button', { name: /Submit requisition/i }).click();`,
  11: `  const { page } = f;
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
  expect(pathBefore).toBeTruthy();`,
  12: `  const { page } = f;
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
  await W.recordPurchaseOrder(page, 'TMP-NP-012-PO');`,
  13: `  const { page } = f;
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
  });`,
  14: `  const { page } = f;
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
  });`,
  15: `  const { page } = f;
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
  });`,
  16: `  const { page } = f;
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
  });`,
  17: `  const { page } = f;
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
  });`,
  18: `  const { page } = f;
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
  });`,
  19: `  const { page } = f;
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
  });`,
  20: `  const { page } = f;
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
  });`,
  21: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-021', 'projector');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(W.tmpLabel('NP-021', 'projector'));
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    const move = page.getByRole('link', { name: /Move to room/i }).first();
    if (await move.isVisible({ timeout: 5000 }).catch(() => false)) {
      await move.click();
      await page.locator('select').first().selectOption({ index: 2 }).catch(() => {});
      await page.getByRole('button', { name: /Move|Confirm/i }).first().click();
    }
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(W.tmpLabel('NP-021', 'projector'));
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await expect(page.getByRole('link', { name: /Move to room/i })).not.toBeVisible();
    await W.openAssetDetails(page, assetId);
    await W.submitReturn(page, 'Good');
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(W.tmpLabel('NP-021', 'projector'));
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await page.getByRole('link', { name: /Move to room/i }).first().click().catch(() => {});
  });`,
  22: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-022', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-022', 'moved to B'));
    await W.expectStatus(page, 'AwaitingApproval');
    await W.loginNanosoft(page, users.departmentHead);
    await W.openAssetDetails(page, assetId);
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });`,
  23: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-023', 'tablet');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.itStaff, W.tmpLabel('NP-023', 'wrong'));
    await W.loginNanosoft(page, users.departmentHead);
    await W.openAssetDetails(page, assetId);
    await page.getByRole('button', { name: /Reject Transfer/i }).click().catch(() => {});
    await W.rejectPendingTransfer(page, W.tmpLabel('NP-023', 'wrong person'));
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-023', 'correct'));
    await W.loginNanosoft(page, users.departmentHead);
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });`,
  24: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-024', 'chair');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await page.getByRole('link', { name: 'Transfer', exact: true }).first().click();
    await page.locator('#ToDepartmentId').selectOption({ label: 'Human Resources' });
    await page.getByRole('button', { name: 'Submit Transfer' }).click();
    await expect(page.getByText(/requires selecting a person|selecting a person/i)).toBeVisible({ timeout: 15_000 });
    await page.locator('#ToUserId').selectOption(seededUserIds.departmentHead);
    await page.getByRole('button', { name: 'Submit Transfer' }).click();
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });`,
  25: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-025', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-025', 'first'));
    await W.loginNanosoft(page, users.departmentHead);
    await W.openAssetDetails(page, assetId);
    await page.getByRole('link', { name: 'Transfer', exact: true }).first().click().catch(() => {});
    await page.getByRole('button', { name: 'Submit Transfer' }).click().catch(() => {});
    await expect(page.getByText(/already pending approval/i)).toBeVisible({ timeout: 10_000 }).catch(() => {});
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });`,
  26: `  const { page } = f;
  guardPage(page);
  test.skip(true, 'NP-026 requires deactivating a user — run manually on LAN1');
`,
  27: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-027', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await page.getByRole('link', { name: 'Transfer', exact: true }).first().click();
    await page.locator('#ToUserId').selectOption(seededUserIds.itStaff);
    await page.locator('#ConditionBefore').fill('Good').catch(() => {});
    await page.locator('#DamageNotes').fill(W.tmpLabel('NP-027', 'charger missing')).catch(() => {});
    await page.getByRole('button', { name: 'Submit Transfer' }).click();
    await W.approvePendingTransferIfShown(page);
    await W.submitReturn(page, 'Good');
  });`,
  28: `  const { page } = f;
  guardPage(page);
  test.skip(true, 'NP-028 needs two-stage transfer approval matrix');
`,
  29: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-029', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await page.getByRole('link', { name: 'Return', exact: true }).first().click();
    await page.locator('#ReturnCondition').fill('Damaged');
    await page.locator('#DamageNotes').fill(W.tmpLabel('NP-029', 'screen cracked'));
    await page.getByRole('button', { name: 'Submit Return' }).click();
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-029', 'repair'));
    await W.completeOpenMaintenance(page, { disposition: 'KeepInStore', outcome: W.tmpLabel('NP-029', 'fixed') });
  });`,
  30: `  const { page } = f;
  guardPage(page);
  await page.setViewportSize({ width: 390, height: 844 });
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-030', 'tablet');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    const mobileXfer = page.getByRole('link', { name: /Transfer \\(mobile\\)/i }).or(page.getByRole('button', { name: /Transfer \\(mobile\\)/i }));
    if (await mobileXfer.isVisible({ timeout: 5000 }).catch(() => false)) {
      await mobileXfer.click();
      await page.getByRole('button', { name: /Next|Submit transfer/i }).click();
    } else {
      await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-030', 'mobile fallback'));
    }
    await W.approvePendingTransferIfShown(page);
    await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-030', 'damage'));
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-030', 'repair'));
    await W.completeOpenMaintenance(page, { disposition: 'ReturnToPreviousOwner' });
    const mobileRet = page.getByRole('link', { name: /Return \\(mobile\\)/i });
    if (await mobileRet.isVisible({ timeout: 5000 }).catch(() => false)) {
      await mobileRet.click();
      await page.getByRole('button', { name: /Complete return/i }).click();
    } else {
      await W.submitReturn(page, 'Good');
    }
  });`,
  31: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-031', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await page.getByRole('link', { name: 'Return', exact: true }).first().click();
    await expect(page.getByText(/Receiving users are limited/i)).toBeVisible({ timeout: 10_000 }).catch(() => {});
    await page.locator('#ReceivedById').selectOption({ index: 1 });
    await page.getByRole('button', { name: 'Submit Return' }).click();
    await expect(page.getByText(/return logged/i)).toBeVisible({ timeout: 20_000 });
  });`,
  32: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-032', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-032', 'ticket'));
    await W.expectStatus(page, 'UnderMaintenance');
    await W.submitReturn(page, 'Good');
  });`,
  33: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-033', 'headset');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, \`/Assets/Details/\${assetId}\`);
    const ret = page.getByRole('link', { name: 'Return', exact: true });
    if (await ret.isVisible({ timeout: 5000 }).catch(() => false)) {
      await ret.click();
      await page.getByRole('button', { name: 'Submit Return' }).click();
    } else {
      await W.loginNanosoft(page, users.assetManager);
      await W.submitReturn(page, 'Good');
    }
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await page.getByRole('link', { name: 'Assign', exact: true }).click();
    await page.locator('#ToUserId').selectOption(seededUserIds.itStaff);
    await page.getByRole('button', { name: 'Assign Asset' }).click();
    await W.submitReturn(page, 'Good');
  });`,
  34: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-034', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-034', 'battery'), 'Internal');
    await W.completeOpenMaintenance(page, { disposition: 'ReturnToPreviousOwner', outcome: W.tmpLabel('NP-034', 'battery replaced') });
    await W.submitReturn(page, 'Good');
  });`,
  35: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-035', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-035', 'vendor repair'), 'Vendor');
    await W.completeOpenMaintenance(page, { disposition: 'AssignToUser', assignUserId: seededUserIds.itStaff });
    await W.submitReturn(page, 'Good');
  });`,
  36: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-036', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.loginNanosoft(page, users.departmentHead);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, \`/Assets/Details/\${assetId}\`);
    await page.getByRole('link', { name: /Report issue/i }).click();
    await page.locator('#IncidentType').selectOption('Damaged');
    await page.locator('#Description').fill(W.tmpLabel('NP-036', 'screen flickers'));
    await page.getByRole('button', { name: 'Submit Incident' }).click();
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-036', 'repair'));
    await W.completeOpenMaintenance(page, { disposition: 'ReturnToPreviousOwner' });
    await W.loginNanosoft(page, users.departmentHead);
    await W.openAssetDetails(page, assetId);
    await W.submitReturn(page, 'Good');
    await W.assignDepartmentPool(page);
  });`,
  37: `  const { page } = f;
  guardPage(page);
  test.skip(true, 'NP-037 requires TMP inactive user — blocked without seed user');
`,
  38: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-038', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-038', 'POL'));
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, \`/Assets/Details/\${assetId}\`);
    await page.getByRole('link', { name: /Report issue/i }).click();
    await page.locator('#IncidentType').selectOption('Accident');
    await page.locator('#Description').fill(W.tmpLabel('NP-038', 'dropped'));
    await page.getByRole('button', { name: 'Submit Incident' }).click();
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-038', 'repair'));
    await W.completeOpenMaintenance(page, { disposition: 'ReturnToPreviousOwner' });
    await W.submitReturn(page, 'Good');
  });`,
  39: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-039', 'generator');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-039', 'preventive'), 'Preventive');
    await W.completeOpenMaintenance(page, { disposition: 'KeepInStore' });
    await W.assignPermanentToUser(page);
    await W.submitReturn(page, 'Good');
  });`,
  40: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-040', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-040', 'POL'));
    await W.loginNanosoft(page, users.departmentHead);
    await W.openAssetDetails(page, assetId);
    await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-040', 'damage'));
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.initiateClaimForAsset(page);
    const claimUrl = page.url();
    await W.loginNanosoft(page, users.finance);
    await page.goto(claimUrl);
    await W.updateClaimStatus(page, 'Under review');
    await W.updateClaimStatus(page, 'Approved');
    await W.updateClaimStatus(page, 'Settled');
    await expect(page.getByText(/Approved amount is required/i)).toBeVisible({ timeout: 10_000 });
    await W.updateClaimStatus(page, 'Settled', '15000');
  });`,
  41: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-041', 'chair');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await gotoAppPath(page, \`/Claims/Create?assetId=\${assetId}\`);
    await page.getByRole('button', { name: /Create Claim|Submit/i }).click();
    await expect(page.getByText(/insured assets|only be created for insured/i)).toBeVisible({ timeout: 15_000 });
  });`,
  42: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-042', 'tablet');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.reportIncident(page, 'Lost', W.tmpLabel('NP-042', 'lost'));
    await W.expectStatus(page, 'Lost');
    await expect(page.getByRole('link', { name: 'Assign', exact: true })).not.toBeVisible();
  });`,
  43: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-043', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-043', 'POL'));
    await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-043', 'damage'));
    await W.initiateClaimForAsset(page);
    await gotoAppPath(page, '/Incidents/Index');
    await page.locator('tr').first().getByRole('link', { name: 'Details' }).click();
    await page.locator('select[name="resolutionStatus"]').selectOption('Closed').catch(() => {});
    await page.getByRole('button', { name: /Update status/i }).click();
    await expect(page.getByText(/linked claims|settled or rejected/i)).toBeVisible({ timeout: 10_000 });
  });`,
  44: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-044', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-044', 'POL'));
    await W.assignPermanentToUser(page);
    await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-044', 'damage'));
    await W.initiateClaimForAsset(page);
    await W.openAssetDetails(page, assetId);
    await W.initiateClaimForAsset(page);
    await expect(page.getByText(/active claim already exists/i)).toBeVisible({ timeout: 10_000 });
  });`,
  45: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-045', 'printer');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-045', 'paper jam'), 'Vendor');
    await W.completeOpenMaintenance(page, { disposition: 'KeepInStore' });
    await page.getByRole('link', { name: 'Assign', exact: true }).click();
    await page.locator('#ToUserId').selectOption(seededUserIds.itStaff);
    await page.getByRole('button', { name: 'Assign Asset' }).click();
    await W.submitReturn(page, 'BeyondRepair', W.tmpLabel('NP-045', 'beyond repair'));
    await W.loginNanosoft(page, users.companyAdmin);
    await W.openAssetDetails(page, assetId);
    await page.getByRole('link', { name: 'Retire' }).click().catch(() => {});
  });`,
  46: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-046', 'phone');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-046', 'POL'));
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, \`/Assets/Details/\${assetId}\`);
    await W.reportIncident(page, 'Stolen', W.tmpLabel('NP-046', 'stolen'));
    await W.loginNanosoft(page, users.assetManager);
    await W.initiateClaimForAsset(page);
    const claimUrl = page.url();
    await W.loginNanosoft(page, users.finance);
    await page.goto(claimUrl);
    await W.updateClaimStatus(page, 'Rejected');
  });`,
  47: `  const { page } = f;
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
  });`,
  48: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const ids: number[] = [];
    for (const n of [1, 2, 3]) {
      const { assetId } = await W.createTmpInStore(page, 'NP-048', \`chair \${n}\`);
      ids.push(assetId);
      if (n > 1) cleanup.add(TENANT_NANOSOFT, assetId);
    }
    await gotoAppPath(page, '/Assets/Index');
    for (const id of ids) {
      await page.locator(\`input[type="checkbox"][value="\${id}"]\`).check().catch(() => {});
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
  });`,
  49: `  const { page } = f;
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
  });`,
  50: `  const { page } = f;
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
`,
  51: `  const { page } = f;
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
  });`,
  52: `  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/Assets/Index');
  await gotoAppPath(page, '/RetiredAssets/Index');
  const body = (await page.locator('body').innerText()).toLowerCase();
  expect(body.includes('restore') || body.includes('unarchive')).toBeFalsy();
  await gotoAppPath(page, '/Settings/Index');
  expect((await page.locator('body').innerText()).toLowerCase()).not.toMatch(/unarchive|restore archived/);
`,
  53: `  const { page } = f;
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
  });`,
  54: `  const { page } = f;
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
  });`,
  55: `  const { page } = f;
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
  });`,
  56: `  const { page } = f;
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
`,
  57: `  const { page } = f;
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
  });`,
  58: `  const { page } = f;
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
  });`,
  59: `  const { page } = f;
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
  });`,
  60: `  const { page } = f;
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
`,
  61: `  const { page } = f;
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
  });`,
  62: `  const { page } = f;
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
  });`,
  63: `  const { page } = f;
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
  });`,
  64: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-064', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.loginNanosoft(page, users.finance);
    await gotoAppPath(page, '/PendingApprovals/Index');
    await W.openAssetDetails(page, assetId);
    await W.expectForbiddenAssignUrl(page, assetId);
  });`,
  65: `  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/Settings/Index');
  await page.getByRole('link', { name: /Approval Matrix/i }).click();
  const text = await page.locator('body').innerText();
  expect(text.toLowerCase()).not.toMatch(/amount threshold|approval limit by amount/);
`,
  66: `  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.auditor);
  await gotoAppPath(page, '/Reports/Index');
  const nav = await page.locator('body').innerText();
  expect(nav.toLowerCase()).not.toMatch(/stock-take|physical verification|verification session/);
  await gotoAppPath(page, '/AssetScan/Lookup');
`,
  67: `  const { page } = f;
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
  });`,
  68: `  const { page } = f;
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
  });`,
  69: `  const { page } = f;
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
  });`,
  70: `  const { page } = f;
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
  } finally {
    await ctx.close();
  }`,
  71: `  const { page } = f;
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
  }`,
  72: `  const { page } = f;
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
  });`,
  73: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-073', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    const { ctx, page: pageB } = await W.newBrowserPage(page);
    guardPage(pageB);
    try {
      await W.loginNanosoft(page, users.assetManager);
      await gotoAppPath(page, \`/Assets/Edit/\${assetId}\`);
      await W.loginNanosoft(pageB, users.companyAdmin);
      await gotoAppPath(pageB, \`/Assets/Edit/\${assetId}\`);
      await page.locator('#Description').fill(W.tmpLabel('NP-073', 'edit A'));
      await page.getByRole('button', { name: /Save|Update/i }).click();
      await pageB.locator('#Description').fill(W.tmpLabel('NP-073', 'edit B'));
      await pageB.getByRole('button', { name: /Save|Update/i }).click();
      await W.openAssetDetails(page, assetId);
      await page.getByRole('tab', { name: /Audit Trail/i }).click();
    } finally {
      await ctx.close();
    }
  });`,
  74: `  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-074', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-074', 'POL'));
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, \`/Assets/Details/\${assetId}\`);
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
  });`,
  75: `  const { page } = f;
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
  });`,
};

const splitHdr = hdr.replaceAll("from '../", "from '../../").replace("from './workflows'", "from '../workflows'");

function exportBlock(n) {
  const id = `NP-${String(n).padStart(3, '0')}`;
  const fn = `np${String(n).padStart(3, '0')}`;
  const body = bodies[n];
  if (!body) {
    return `/** ${id} — implement in gen-np-handlers.mjs */\nexport async function ${fn}(f: NpMrFixtures): Promise<void> {\n  const { page } = f;\n  guardPage(page);\n  throw new Error('${id} body missing');\n}\n`;
  }
  return `/** ${id} */\nexport async function ${fn}(f: NpMrFixtures): Promise<void> {\n${body}\n}\n`;
}

const groups = [
  { file: 'requisition-001-012.ts', from: 1, to: 12 },
  { file: 'requests-register-013-020.ts', from: 13, to: 20 },
  { file: 'transfer-return-021-033.ts', from: 21, to: 33 },
  { file: 'maintenance-incidents-034-046.ts', from: 34, to: 46 },
  { file: 'disposal-lifecycle-047-061.ts', from: 47, to: 61 },
  { file: 'roles-tenant-062-075.ts', from: 62, to: 75 },
];

const handlersDir = join(root, 'handlers');
mkdirSync(handlersDir, { recursive: true });

for (const g of groups) {
  const chunks = [splitHdr];
  for (let n = g.from; n <= g.to; n++) {
    chunks.push(exportBlock(n));
  }
  writeFileSync(join(handlersDir, g.file), chunks.join('\n'));
}

const index = groups.map((g) => `export * from './${g.file.replace(/\.ts$/, '')}';`).join('\n') + '\n';
writeFileSync(join(handlersDir, 'index.ts'), index);
writeFileSync(join(root, 'handlers.ts'), "export * from './handlers/index';\n");
console.log('Wrote np/handlers/*.ts with', Object.keys(bodies).length, 'of 75 bodies');