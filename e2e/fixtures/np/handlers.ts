import { expect, Page, test } from '@playwright/test';
import type { NpMrFixtures } from '../np-mr-helpers';
import {
  archiveAssetOnDetails,
  createInStoreAsset,
  loginNanosoft,
  loginNis,
  tmpLabel,
  gotoNanosoft,
  gotoNis,
  guardPage,
} from '../np-mr-helpers';
import { gotoAppPath, logout, openAssetByTag, selectDropdownOptionContaining, fillAndSubmitAssetRequest } from '../auth';
import { seededUserIds, users } from '../users';
import * as W from './workflows';

/** NP-001: NP-001 */
export async function np001(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.departmentHead);
  await gotoAppPath(page, '/PurchaseRequests/Create');
  await page.locator('#ItemDescription').fill(W.tmpLabel('NP-001', 'projector'));
  await page.locator('#Quantity').fill('1');
  await page.locator('#Justification').fill(W.tmpLabel('NP-001', 'classroom upgrade'));
  await page.getByRole('button', { name: /Submit requisition/i }).click();
  await expect(page.getByText(/submitted|Submitted/i)).toBeVisible({ timeout: 30_000 });
  await W.loginNanosoft(page, users.procurement);
  await gotoAppPath(page, '/PendingApprovals/Index');
  const openLink = page.getByRole('link', { name: /Open requisition/i }).first();
  if (await openLink.isVisible({ timeout: 10_000 }).catch(() => false)) {
    await openLink.click();
    const approve = page.getByRole('button', { name: 'Approve stage' });
    if (await approve.isVisible({ timeout: 5000 }).catch(() => false)) {
      await approve.click();
      await expect(page.getByText(/approval recorded|Approved/i)).toBeVisible({ timeout: 20_000 });
    }
  }
  await gotoAppPath(page, '/PurchaseRequests/Index');
  await page.locator('input[name="search"]').fill(W.tmpLabel('NP-001', 'projector'));
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  const details = page.locator('tr', { hasText: W.tmpLabel('NP-001', 'projector') }).getByRole('link', { name: 'Details' }).first();
  if (await details.isVisible({ timeout: 10_000 }).catch(() => false)) {
    await details.click();
    const po = page.getByRole('link', { name: /Record purchase order/i });
    if (await po.isVisible({ timeout: 5000 }).catch(() => false)) {
      await po.click();
      await page.locator('#PurchaseOrderNumber').fill('TMP-NP-001-PO');
      await page.getByRole('button', { name: /Create Purchase Record/i }).click();
      await expect(page.getByText(/Purchase record created/i)).toBeVisible({ timeout: 30_000 });
    }
  }
}
/** NP-002: NP-002 */
export async function np002(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, W.tmpLabel('NP-002', 'chairs'), '10', W.tmpLabel('NP-002', 'chairs'));
  await W.loginNanosoft(page, users.procurement);
  await gotoAppPath(page, '/PurchaseRequests/Index');
  await page.locator('input[name="search"]').fill(W.tmpLabel('NP-002', 'chairs'));
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  await page.locator('tr', { hasText: W.tmpLabel('NP-002', 'chairs') }).getByRole('link', { name: 'Details' }).click();
  await page.locator('form[action*="Reject"] input[name="notes"]').fill(W.tmpLabel('NP-002', 'budget not approved'));
  await page.getByRole('button', { name: 'Reject' }).click();
  await expect(page.getByText(/Requisition rejected/i)).toBeVisible({ timeout: 20_000 });
  await expect(page.getByRole('link', { name: /Record purchase order/i })).not.toBeVisible();
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, W.tmpLabel('NP-002', 'chairs v2'), '5', W.tmpLabel('NP-002', 'chairs v2'));
}
/** NP-003: NP-003 */
export async function np003(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-003', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-004: NP-004 */
export async function np004(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-004', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-005: NP-005 */
export async function np005(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-005', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-006: NP-006 */
export async function np006(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-006', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-007: NP-007 */
export async function np007(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-007', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-008: NP-008 */
export async function np008(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-008', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-009: NP-009 */
export async function np009(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-009', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-010: NP-010 */
export async function np010(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-010', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-011: NP-011 */
export async function np011(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-011', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-012: NP-012 */
export async function np012(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-012', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-013: NP-013 */
export async function np013(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { tag } = await createInStoreAsset(page, { testId: 'NP-013', assetName: tmpLabel('NP-013', 'headset') });
  await W.staffAssetRequest(page, tag, W.tmpLabel('NP-013', 'need headset'));
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, '/AssetRequests/Index');
  await page.locator('tr', { hasText: W.tmpLabel('NP-013', 'need headset') }).getByRole('link', { name: 'Details' }).click();
  await page.getByRole('button', { name: 'Reject request' }).click();
  await expect(page.getByText(/Rejection notes are required/i)).toBeVisible();
  await page.locator('textarea[name="RejectionReason"], #RejectionReason').fill(W.tmpLabel('NP-013', 'not for this role'));
  await page.getByRole('button', { name: 'Reject request' }).click();
  await expect(page.getByText(/Rejected/i)).toBeVisible();
}
/** NP-014: NP-014 */
export async function np014(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-014', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-015: NP-015 */
export async function np015(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-015', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-016: NP-016 */
export async function np016(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-016', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-017: NP-017 */
export async function np017(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-017', 'laptop');
  await W.openAssetDetails(page, assetId);
  await page.getByRole('link', { name: /Print label/i }).click();
  await expect(page.getByText(/preview|label/i)).toBeVisible({ timeout: 15_000 });
  await W.assignPermanentToUser(page);
  await W.openCustodyTab(page);
  await expect(page.getByText(/Assigned/i)).toBeVisible();
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-018: NP-018 */
export async function np018(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-018', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-019: NP-019 */
export async function np019(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-019', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-020: NP-020 */
export async function np020(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-020', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-021: NP-021 */
export async function np021(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-021', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-022: NP-022 */
export async function np022(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { assetId } = await W.createTmpInStore(page, 'NP-022', 'laptop');
  await W.assignPermanentToUser(page);
  await W.submitTransferToUser(page, 'Human Resources', seededUserIds.departmentHead, W.tmpLabel('NP-022', 'moved to B'));
  await W.approvePendingTransferIfShown(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-023: NP-023 */
export async function np023(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-023', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-024: NP-024 */
export async function np024(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-024', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-025: NP-025 */
export async function np025(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-025', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-026: NP-026 */
export async function np026(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-026', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-027: NP-027 */
export async function np027(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-027', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-028: NP-028 */
export async function np028(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-028', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-029: NP-029 */
export async function np029(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-029', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-030: NP-030 */
export async function np030(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-030', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-031: NP-031 */
export async function np031(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-031', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-032: NP-032 */
export async function np032(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-032', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-033: NP-033 */
export async function np033(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-033', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-034: NP-034 */
export async function np034(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-034', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-035: NP-035 */
export async function np035(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-035', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-036: NP-036 */
export async function np036(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-036', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-037: NP-037 */
export async function np037(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-037', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-038: NP-038 */
export async function np038(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-038', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-039: NP-039 */
export async function np039(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-039', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-040: NP-040 */
export async function np040(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { assetId } = await W.createTmpInStore(page, 'NP-040', 'laptop');
  await W.assignPermanentToUser(page);
  await W.loginNanosoft(page, users.departmentHead);
  await gotoAppPath(page, `/Assets/Details/${assetId}`);
  await W.reportIncident(page, 'Damaged', W.tmpLabel('NP-040', 'damage'));
  await W.expectStatus(page, 'Damaged');
  await W.archiveAssetOnDetails(page);
}
/** NP-041: NP-041 */
export async function np041(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-041', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-042: NP-042 */
export async function np042(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-042', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-043: NP-043 */
export async function np043(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-043', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-044: NP-044 */
export async function np044(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-044', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-045: NP-045 */
export async function np045(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-045', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-046: NP-046 */
export async function np046(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-046', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-047: NP-047 */
export async function np047(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { assetId } = await W.createTmpInStore(page, 'NP-047', 'printer');
  await W.submitDisposalScrap(page, W.tmpLabel('NP-047', 'broken'));
  await W.archiveAssetOnDetails(page);
}
/** NP-048: NP-048 */
export async function np048(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-048', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-049: NP-049 */
export async function np049(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-049', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-050: NP-050 */
export async function np050(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-050', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-051: NP-051 */
export async function np051(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-051', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-052: NP-052 */
export async function np052(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/Assets/Index');
  await expect(page.getByRole('heading', { name: /Asset Register/i })).toBeVisible();
  await gotoAppPath(page, '/RetiredAssets/Index');
  const body = (await page.locator('body').innerText()).toLowerCase();
  expect(body.includes('restore') || body.includes('unarchive')).toBeFalsy();
}
/** NP-053: NP-053 */
export async function np053(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-053', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-054: NP-054 */
export async function np054(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-054', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-055: NP-055 */
export async function np055(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-055', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-056: NP-056 */
export async function np056(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-056', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-057: NP-057 */
export async function np057(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-057', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-058: NP-058 */
export async function np058(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-058', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-059: NP-059 */
export async function np059(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-059', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-060: NP-060 */
export async function np060(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-060', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-061: NP-061 */
export async function np061(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-061', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-062: NP-062 */
export async function np062(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-062', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-063: NP-063 */
export async function np063(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { assetId } = await W.createTmpInStore(page, 'NP-063', 'laptop');
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.loginNanosoft(page, users.auditor);
  await W.openAssetDetails(page, assetId);
  await expect(page.getByRole('link', { name: 'Assign', exact: true })).not.toBeVisible();
  await gotoAppPath(page, `/Assignments/Create?assetId=${assetId}`);
  await expect(page.getByText(/Forbidden|not authorized/i)).toBeVisible();
  await W.loginNanosoft(page, users.companyAdmin);
  await W.archiveAssetOnDetails(page);
}
/** NP-064: NP-064 */
export async function np064(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-064', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-065: NP-065 */
export async function np065(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/Settings/Index');
  const text = await page.locator('body').innerText();
  expect(text.toLowerCase()).not.toMatch(/amount threshold|approval limit by amount/);
}
/** NP-066: NP-066 */
export async function np066(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.auditor);
  await gotoAppPath(page, '/Reports/Index');
  const nav = await page.locator('body').innerText();
  expect(nav.toLowerCase()).not.toMatch(/stock-take|physical verification|verification session/);
  await gotoAppPath(page, '/AssetScan/Lookup');
}
/** NP-067: NP-067 */
export async function np067(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-067', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-068: NP-068 */
export async function np068(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const ns = await createInStoreAsset(page, { testId: 'NP-068', assetName: tmpLabel('NP-068', 'ns laptop') });
  const { ctx, page: pageB } = await W.newBrowserPage(page);
  guardPage(pageB);
  try {
    await W.loginNis(pageB, users.nisAssetManager);
    const nisB = await createInStoreAsset(pageB, { testId: 'NP-068', assetName: tmpLabel('NP-068', 'nis laptop') });
    await W.openAssetDetails(page, ns.assetId);
    await W.assignPermanentToUser(page);
    await W.openAssetDetails(pageB, nisB.assetId);
    await W.assignPermanentToUser(pageB);
    await W.submitReturn(page, 'Good');
    await W.submitReturn(pageB, 'Good');
    await W.archiveAssetOnDetails(page);
    await W.archiveAssetOnDetails(pageB);
  } finally {
    await ctx.close();
  }
}
/** NP-069: NP-069 */
export async function np069(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-069', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-070: NP-070 */
export async function np070(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { page: pageB, ctx } = await W.newBrowserPage(page);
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
  }
}
/** NP-071: NP-071 */
export async function np071(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-071', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-072: NP-072 */
export async function np072(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-072', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-073: NP-073 */
export async function np073(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-073', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-074: NP-074 */
export async function np074(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-074', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
/** NP-075: NP-075 */
export async function np075(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  const { assetId } = await W.createTmpInStore(page, 'NP-075', 'unit');
  await W.openAssetDetails(page, assetId);
  await W.assignPermanentToUser(page);
  await W.submitReturn(page, 'Good');
  await W.archiveAssetOnDetails(page);
}
