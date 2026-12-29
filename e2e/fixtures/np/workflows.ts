import { expect, Page, test } from '@playwright/test';
import {
  gotoAppPath,
  openAssetByTag,
  openCustodyTab,
  openDisposalWorkflow,
  parseAssetIdFromUrl,
  selectDropdownOptionContaining,
  fillAndSubmitAssetRequest,
  logout,
} from '../auth';
import {
  archiveAssetOnDetails,
  createInStoreAsset,
  gotoNanosoft,
  loginNanosoft,
  loginNis,
  searchAndOpenAssetByName,
  tmpLabel,
} from '../np-mr-helpers';
import { seededUserIds, users } from '../users';

export async function assignPermanentToUser(
  page: Page,
  userId: string = seededUserIds.staff,
): Promise<void> {
  await page.getByRole('link', { name: 'Assign', exact: true }).click();
  await page.locator('#AssignmentType').selectOption('Permanent');
  await page.locator('#ToUserId').selectOption(userId);
  await page.getByRole('button', { name: 'Assign Asset' }).click();
  await expect(page.getByText(/assigned successfully/i)).toBeVisible({ timeout: 30_000 });
}

export async function submitReturn(
  page: Page,
  condition: string,
  damageNotes?: string,
): Promise<void> {
  await page.getByRole('link', { name: 'Return', exact: true }).first().click();
  await page.locator('#ReceivedById').selectOption({ index: 1 });
  await page.locator('#ReturnCondition').fill(condition);
  if (damageNotes) {
    const notes = page.locator('#DamageNotes, textarea[name="DamageNotes"]');
    if (await notes.isVisible({ timeout: 2000 }).catch(() => false)) {
      await notes.fill(damageNotes);
    }
  }
  await page.getByRole('button', { name: 'Submit Return' }).click();
  await expect(page.getByText(/return logged/i)).toBeVisible({ timeout: 30_000 });
}

export async function createTmpInStore(
  page: Page,
  testId: string,
  suffix: string,
  serial?: string,
): Promise<{ assetId: number; tag: string }> {
  await loginNanosoft(page, users.assetManager);
  return createInStoreAsset(page, {
    testId,
    assetName: tmpLabel(testId, suffix),
    serialNumber: serial,
  });
}

export async function openAssetDetails(page: Page, assetId: number): Promise<void> {
  await gotoAppPath(page, `/Assets/Details/${assetId}`);
}

export async function expectStatus(page: Page, status: string): Promise<void> {
  await expect(page.getByRole('status').getByText(status, { exact: true })).toBeVisible({
    timeout: 15_000,
  });
}

export async function submitTransferToUser(
  page: Page,
  departmentLabel: string,
  userId: string,
  reason: string,
): Promise<void> {
  await page.getByRole('link', { name: 'Transfer', exact: true }).first().click();
  await page.locator('#ToDepartmentId').selectOption({ label: departmentLabel });
  await page.locator('#ToUserId').selectOption(userId);
  await page.locator('#Reason').fill(reason);
  await page.getByRole('button', { name: 'Submit Transfer' }).click();
  await expect(
    page.getByRole('alert').filter({ hasText: /Transfer request submitted|Transfer recorded/i }),
  ).toBeVisible({ timeout: 20_000 });
}

export async function approvePendingTransferIfShown(page: Page): Promise<void> {
  if (await page.getByText('Pending Transfer Requests').isVisible({ timeout: 3000 }).catch(() => false)) {
    await openCustodyTab(page);
    const btn = page.getByRole('button', { name: 'Approve Transfer' });
    if (await btn.isVisible({ timeout: 3000 }).catch(() => false)) {
      await btn.click();
      await expect(page.getByText(/Transfer approval recorded|Transfer approved/i)).toBeVisible({
        timeout: 20_000,
      });
    }
  }
}

export async function reportIncident(
  page: Page,
  type: string,
  description: string,
): Promise<void> {
  await page.getByRole('link', { name: 'Incident', exact: true }).click();
  await page.locator('#IncidentType').selectOption(type);
  await page.locator('#Severity').selectOption({ index: 1 });
  await page.locator('#Description').fill(description);
  await page.getByRole('button', { name: 'Submit Incident' }).click();
  await expect(page.getByText(/Incident reported/i)).toBeVisible({ timeout: 20_000 });
}

export async function createMaintenanceTicket(page: Page, issue: string, type = 'Corrective'): Promise<void> {
  await page.locator('a[href*="Maintenance/Create"]').first().click();
  await page.locator('#MaintenanceType').selectOption(type);
  await page.locator('#ReportedIssue').fill(issue);
  await page.getByRole('button', { name: 'Create Ticket' }).click();
  await expect(page.getByText(/Maintenance ticket created/i)).toBeVisible({ timeout: 20_000 });
}

export async function submitDisposalScrap(page: Page, reason: string): Promise<void> {
  await openDisposalWorkflow(page);
  await page.locator('select[name="disposalMethod"]').selectOption({ index: 1 });
  await page.locator('input[name="disposalReason"]').fill(reason);
  await page.getByRole('button', { name: /Submit disposal request/i }).click();
  await expect(page.getByText(/Disposal request submitted/i)).toBeVisible({ timeout: 20_000 });
}

export async function submitSimpleRequisition(
  page: Page,
  itemName: string,
  qty: string,
  justification: string,
): Promise<void> {
  await gotoAppPath(page, '/PurchaseRequests/Create');
  await page.locator('#ItemDescription').fill(itemName);
  await page.locator('#Quantity').fill(qty);
  await page.locator('#Justification').fill(justification);
  await page.getByRole('button', { name: /Submit requisition/i }).click();
  await expect(page.getByText(/Requisition submitted|Submitted/i)).toBeVisible({ timeout: 30_000 });
}

export async function skipIfMissing(
  condition: boolean,
  reason: string,
): Promise<void> {
  if (!condition) {
    test.skip(true, reason);
  }
}

export async function newBrowserPage(
  page: Page,
): Promise<{ ctx: import('@playwright/test').BrowserContext; page: Page }> {
  const browser = page.context().browser();
  if (!browser) {
    throw new Error('Browser not available for second context');
  }
  const ctx = await browser.newContext();
  const second = await ctx.newPage();
  return { ctx, page: second };
}

export async function staffAssetRequest(
  page: Page,
  assetName: string,
  justification: string,
): Promise<void> {
  await loginNanosoft(page, users.staff);
  await gotoAppPath(page, '/AssetRequests/Create');
  await fillAndSubmitAssetRequest(page, {
    department: 'Human Resources',
    category: 'IT Equipment',
    assetName,
    justification,
  });
  await expect(page.getByText(/request submitted/i)).toBeVisible({ timeout: 20_000 });
}

export {
  logout,
  archiveAssetOnDetails,
  openAssetByTag,
  openCustodyTab,
  parseAssetIdFromUrl,
  users,
  seededUserIds,
  loginNanosoft,
  loginNis,
  tmpLabel,
  gotoAppPath,
  createInStoreAsset,
};