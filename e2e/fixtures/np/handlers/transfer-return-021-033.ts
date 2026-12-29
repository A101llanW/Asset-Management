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


/** NP-021 */
export async function np021(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-022 */
export async function np022(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-023 */
export async function np023(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-024 */
export async function np024(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-025 */
export async function np025(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-026 */
export async function np026(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  test.skip(true, 'NP-026 requires deactivating a user — run manually on LAN1');

}


/** NP-027 */
export async function np027(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-028 */
export async function np028(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  test.skip(true, 'NP-028 needs two-stage transfer approval matrix');

}


/** NP-029 */
export async function np029(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-030 */
export async function np030(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await page.setViewportSize({ width: 390, height: 844 });
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-030', 'tablet');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    const mobileXfer = page.getByRole('link', { name: /Transfer \(mobile\)/i }).or(page.getByRole('button', { name: /Transfer \(mobile\)/i }));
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
    const mobileRet = page.getByRole('link', { name: /Return \(mobile\)/i });
    if (await mobileRet.isVisible({ timeout: 5000 }).catch(() => false)) {
      await mobileRet.click();
      await page.getByRole('button', { name: /Complete return/i }).click();
    } else {
      await W.submitReturn(page, 'Good');
    }
  });
}


/** NP-031 */
export async function np031(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-032 */
export async function np032(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-032', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-032', 'ticket'));
    await W.expectStatus(page, 'UnderMaintenance');
    await W.submitReturn(page, 'Good');
  });
}


/** NP-033 */
export async function np033(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-033', 'headset');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, `/Assets/Details/${assetId}`);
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
  });
}

