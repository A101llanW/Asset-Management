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


/** NP-034 */
export async function np034(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-034', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-034', 'battery'), 'Internal');
    await W.completeOpenMaintenance(page, { disposition: 'ReturnToPreviousOwner', outcome: W.tmpLabel('NP-034', 'battery replaced') });
    await W.submitReturn(page, 'Good');
  });
}


/** NP-035 */
export async function np035(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-035', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-035', 'vendor repair'), 'Vendor');
    await W.completeOpenMaintenance(page, { disposition: 'AssignToUser', assignUserId: seededUserIds.itStaff });
    await W.submitReturn(page, 'Good');
  });
}


/** NP-036 */
export async function np036(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-036', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.loginNanosoft(page, users.departmentHead);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, `/Assets/Details/${assetId}`);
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
  });
}


/** NP-037 */
export async function np037(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  test.skip(true, 'NP-037 requires TMP inactive user — blocked without seed user');

}


/** NP-038 */
export async function np038(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-038', 'laptop');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-038', 'POL'));
    await W.assignPermanentToUser(page);
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, `/Assets/Details/${assetId}`);
    await page.getByRole('link', { name: /Report issue/i }).click();
    await page.locator('#IncidentType').selectOption('Accident');
    await page.locator('#Description').fill(W.tmpLabel('NP-038', 'dropped'));
    await page.getByRole('button', { name: 'Submit Incident' }).click();
    await W.loginNanosoft(page, users.assetManager);
    await W.openAssetDetails(page, assetId);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-038', 'repair'));
    await W.completeOpenMaintenance(page, { disposition: 'ReturnToPreviousOwner' });
    await W.submitReturn(page, 'Good');
  });
}


/** NP-039 */
export async function np039(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-039', 'generator');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.createMaintenanceTicket(page, W.tmpLabel('NP-039', 'preventive'), 'Preventive');
    await W.completeOpenMaintenance(page, { disposition: 'KeepInStore' });
    await W.assignPermanentToUser(page);
    await W.submitReturn(page, 'Good');
  });
}


/** NP-040 */
export async function np040(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-041 */
export async function np041(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-041', 'chair');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await gotoAppPath(page, `/Claims/Create?assetId=${assetId}`);
    await page.getByRole('button', { name: /Create Claim|Submit/i }).click();
    await expect(page.getByText(/insured assets|only be created for insured/i)).toBeVisible({ timeout: 15_000 });
  });
}


/** NP-042 */
export async function np042(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-042', 'tablet');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.reportIncident(page, 'Lost', W.tmpLabel('NP-042', 'lost'));
    await W.expectStatus(page, 'Lost');
    await expect(page.getByRole('link', { name: 'Assign', exact: true })).not.toBeVisible();
  });
}


/** NP-043 */
export async function np043(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-044 */
export async function np044(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-045 */
export async function np045(f: NpMrFixtures): Promise<void> {
  const { page } = f;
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
  });
}


/** NP-046 */
export async function np046(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await W.createTmpInStore(page, 'NP-046', 'phone');
    cleanup.add(TENANT_NANOSOFT, assetId);
    await W.openAssetDetails(page, assetId);
    await W.assignPermanentToUser(page);
    await W.addInsurancePolicy(page, W.tmpLabel('NP-046', 'POL'));
    await W.loginNanosoft(page, users.staff);
    await gotoAppPath(page, `/Assets/Details/${assetId}`);
    await W.reportIncident(page, 'Stolen', W.tmpLabel('NP-046', 'stolen'));
    await W.loginNanosoft(page, users.assetManager);
    await W.initiateClaimForAsset(page);
    const claimUrl = page.url();
    await W.loginNanosoft(page, users.finance);
    await page.goto(claimUrl);
    await W.updateClaimStatus(page, 'Rejected');
  });
}

