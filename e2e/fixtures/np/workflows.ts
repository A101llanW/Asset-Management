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

export async function searchOpenRequisitionDetails(page: Page, itemText: string): Promise<void> {
  await gotoAppPath(page, '/PurchaseRequests/Index');
  await page.locator('input[name="search"]').fill(itemText);
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  await page
    .locator('tr', { hasText: itemText })
    .getByRole('link', { name: 'Details' })
    .first()
    .click();
}

export async function openPendingRequisitionByItem(page: Page, itemText: string): Promise<void> {
  await gotoAppPath(page, '/PendingApprovals/Index');
  const open = page.locator('tr', { hasText: itemText }).getByRole('link', { name: /Open requisition/i });
  if (await open.isVisible({ timeout: 10_000 }).catch(() => false)) {
    await open.click();
    return;
  }
  await searchOpenRequisitionDetails(page, itemText);
}

export async function approveRequisitionStage(page: Page, notes?: string): Promise<void> {
  const notesField = page.locator('form[action*="Approve"] input[name="notes"]');
  if (notes && (await notesField.isVisible({ timeout: 2000 }).catch(() => false))) {
    await notesField.fill(notes);
  }
  await page.getByRole('button', { name: 'Approve stage' }).click();
  await expect(page.getByText(/approval recorded|Approved/i)).toBeVisible({ timeout: 25_000 });
}

export async function rejectRequisition(page: Page, notes: string): Promise<void> {
  await page.locator('form[action*="Reject"] input[name="notes"]').fill(notes);
  await page.getByRole('button', { name: 'Reject' }).click();
  await expect(page.getByText(/Requisition rejected/i)).toBeVisible({ timeout: 20_000 });
}

export async function recordPurchaseOrder(
  page: Page,
  poNumber: string,
  qty?: string,
): Promise<void> {
  await page.getByRole('link', { name: /Record purchase order/i }).click();
  if (qty) {
    const q = page.locator('#Quantity, #OrderQuantity, input[name="Quantity"]');
    if (await q.first().isVisible({ timeout: 2000 }).catch(() => false)) {
      await q.first().fill(qty);
    }
  }
  await page.locator('#PurchaseOrderNumber').fill(poNumber);
  await page.getByRole('button', { name: /Create Purchase Record/i }).click();
  await expect(page.getByText(/Purchase record created/i)).toBeVisible({ timeout: 30_000 });
}

export async function clickReceiveGoods(page: Page): Promise<void> {
  const link = page.getByRole('link', { name: /Receive goods|Receive Asset/i });
  await expect(link.first()).toBeVisible({ timeout: 15_000 });
  await link.first().click();
}

export async function submitReceiveGoods(
  page: Page,
  qty: string,
  serialLines?: string,
): Promise<void> {
  const qtyField = page.locator('#QuantityReceived, input[name="QuantityReceived"], .am-receive-qty');
  if (await qtyField.first().isVisible({ timeout: 3000 }).catch(() => false)) {
    await qtyField.first().fill(qty);
  } else {
    await page.locator('input[name*="Quantity"]').first().fill(qty);
  }
  if (serialLines) {
    const serialArea = page.locator('#SerialNumbers, textarea[name="SerialNumbers"], textarea.am-serial-lines');
    if (await serialArea.first().isVisible({ timeout: 3000 }).catch(() => false)) {
      await serialArea.first().fill(serialLines);
    } else {
      const expand = page.getByRole('button', { name: /serial number/i });
      if (await expand.isVisible({ timeout: 2000 }).catch(() => false)) {
        await expand.click();
        await page.locator('#receive-serial-input, textarea[name*="Serial"]').first().fill(serialLines);
      }
    }
  }
  await page
    .getByRole('button', { name: /Receive & create assets|Create assets & record receiving/i })
    .click();
}

export async function assignTemporaryToUser(
  page: Page,
  expectedReturnDate: string,
  userId: string = seededUserIds.staff,
): Promise<void> {
  await page.getByRole('link', { name: 'Assign', exact: true }).click();
  await page.locator('#AssignmentType').selectOption('Temporary');
  await page.locator('#ToUserId').selectOption(userId);
  const dateField = page.locator('#ExpectedReturnDate, input[name="ExpectedReturnDate"]');
  await dateField.fill(expectedReturnDate);
  await page.getByRole('button', { name: 'Assign Asset' }).click();
  await expect(page.getByText(/assigned successfully/i)).toBeVisible({ timeout: 30_000 });
}

export async function assignDepartmentPool(
  page: Page,
  departmentLabel = 'Human Resources',
): Promise<void> {
  await page.getByRole('link', { name: 'Assign', exact: true }).click();
  await page.locator('#AssignmentType').selectOption('DepartmentPool');
  await page.locator('#ToDepartmentId').selectOption({ label: departmentLabel });
  await page.getByRole('button', { name: 'Assign Asset' }).click();
  await expect(page.getByText(/assigned successfully/i)).toBeVisible({ timeout: 30_000 });
}

export async function rejectPendingTransfer(page: Page, reason: string): Promise<void> {
  await openCustodyTab(page);
  const reasonField = page.locator(
    '#RejectionReason, textarea[name="RejectionReason"], input[name="RejectionReason"]',
  );
  await reasonField.fill(reason);
  await page.getByRole('button', { name: /Reject Transfer/i }).click();
  await expect(page.getByText(/Transfer request rejected|rejected/i)).toBeVisible({ timeout: 20_000 });
}

export async function completeOpenMaintenance(
  page: Page,
  options: {
    disposition: 'ReturnToPreviousOwner' | 'KeepInStore' | 'AssignToUser';
    outcome?: string;
    assignUserId?: string;
  },
): Promise<void> {
  await page.getByRole('tab', { name: 'Maintenance' }).click();
  await page.getByRole('link', { name: 'Complete', exact: true }).first().click();
  await page.locator('#CompletionDate').fill('2026-12-29');
  await page.locator('#ConditionAfter').selectOption({ index: 1 });
  if (options.outcome) {
    await page.locator('#Outcome').fill(options.outcome);
  }
  await page.locator('#Disposition').selectOption(options.disposition);
  if (options.disposition === 'AssignToUser' && options.assignUserId) {
    await page.locator('#AssignToUserId, select[name="AssignToUserId"]').selectOption(options.assignUserId);
  }
  await page.getByRole('button', { name: 'Complete & close ticket' }).click();
  await expect(page.getByText(/Maintenance ticket completed/i)).toBeVisible({ timeout: 25_000 });
}

export async function addInsurancePolicy(
  page: Page,
  policyNumber: string,
  startDate = '2026-01-01',
  endDate = '2026-12-31',
): Promise<void> {
  await page.getByRole('tab', { name: /Insurance/i }).click();
  await page.getByRole('link', { name: 'Add policy' }).click();
  await page.locator('#PolicyNumber').fill(policyNumber);
  await page.locator('#StartDate').fill(startDate);
  await page.locator('#EndDate').fill(endDate);
  await page.getByRole('button', { name: 'Save policy' }).click();
  await expect(page.getByText(/Insurance policy created/i)).toBeVisible({ timeout: 20_000 });
}

export async function initiateClaimForAsset(page: Page, incidentId?: string): Promise<void> {
  await page.getByRole('tab', { name: /Insurance/i }).click();
  await page.getByRole('link', { name: 'Initiate claim' }).click();
  if (incidentId) {
    await page.locator('#IncidentId').selectOption(incidentId);
  } else {
    const incidentSelect = page.locator('#IncidentId');
    if ((await incidentSelect.locator('option').count()) > 1) {
      await incidentSelect.selectOption({ index: 1 });
    }
  }
  const typeSelect = page.locator('#ClaimTypeSelect');
  if (await typeSelect.isVisible({ timeout: 2000 }).catch(() => false)) {
    await typeSelect.selectOption({ index: 1 });
  }
  await page.getByRole('button', { name: /Create Claim|Submit/i }).click();
  await expect(page.getByText(/Claim initiated|created/i)).toBeVisible({ timeout: 25_000 });
}

export async function updateClaimStatus(
  page: Page,
  statusLabel: string,
  approvedAmount?: string,
): Promise<void> {
  await page.locator('#status').selectOption({ label: statusLabel });
  if (approvedAmount !== undefined) {
    await page.locator('#approvedAmount').fill(approvedAmount);
  }
  await page.getByRole('button', { name: /Update claim/i }).click();
}

export async function approveDisposalIfShown(page: Page): Promise<void> {
  const btn = page.getByRole('button', { name: /Approve disposal/i });
  if (await btn.isVisible({ timeout: 5000 }).catch(() => false)) {
    await btn.click();
    await expect(page.getByText(/disposal approved/i)).toBeVisible({ timeout: 20_000 });
  }
}

export async function rejectDisposal(page: Page, notes: string): Promise<void> {
  await openDisposalWorkflow(page);
  await page.locator('textarea[name="rejectionNotes"], input[name="rejectionNotes"]').fill(notes);
  await page.getByRole('button', { name: /Reject disposal/i }).click();
  await expect(page.getByText(/Disposal request rejected/i)).toBeVisible({ timeout: 20_000 });
}

export async function fulfillAssetRequestAssign(
  page: Page,
  assetNamePart: string,
  userId: string = seededUserIds.staff,
): Promise<void> {
  await selectDropdownOptionContaining(page, 'AssetId', assetNamePart);
  await page.locator('select[name="ToUserId"]').selectOption(userId);
  await page.getByRole('button', { name: /Assign & fulfill|fulfil/i }).click();
  await expect(page.getByText(/fulfilled and asset assigned|request fulfilled/i)).toBeVisible({
    timeout: 25_000,
  });
}

export async function openLatestAssetRequestDetails(page: Page, justificationPart: string): Promise<void> {
  await gotoAppPath(page, '/AssetRequests/Index');
  await page.locator('tr', { hasText: justificationPart }).getByRole('link', { name: 'Details' }).first().click();
}

export async function createNisTmpInStore(
  page: Page,
  testId: string,
  suffix: string,
): Promise<{ assetId: number; tag: string }> {
  await loginNis(page, users.nisAssetManager);
  return createInStoreAsset(page, { testId, assetName: tmpLabel(testId, suffix) });
}

/** Requisition → approve (company admin) → PO recorded; opens purchase details URL. */
export async function submitTmpRequisitionThroughPo(
  page: Page,
  testId: string,
  poNumber: string,
): Promise<string> {
  const item = tmpLabel(testId, 'po-line');
  await loginNanosoft(page, users.departmentHead);
  await submitSimpleRequisition(page, item, '1', item);
  await loginNanosoft(page, users.companyAdmin);
  await openPendingRequisitionByItem(page, item);
  await approveRequisitionStage(page);
  await searchOpenRequisitionDetails(page, item);
  await recordPurchaseOrder(page, poNumber, '1');
  return item;
}

export async function replaceAssetTagWithFirstSpare(
  page: Page,
  assetId: number,
  currentTag: string,
  note: string,
): Promise<void> {
  await gotoAppPath(page, `/Assets/ReplaceTag/${assetId}`);
  const radio = page.locator('input[name="SpareAssetId"]').first();
  await expect(radio, 'Need at least one spare tag in Spare Tags room').toBeVisible({ timeout: 15_000 });
  await radio.check();
  await page.locator('#TypedCurrentTag').fill(currentTag);
  const reasonSelect = page.locator('#Reason');
  await reasonSelect.selectOption({ index: 1 });
  if (/other/i.test(await reasonSelect.inputValue())) {
    await page.locator('#Note').fill(note);
  }
  await page.getByRole('button', { name: 'Continue' }).click();
  await page.getByRole('button', { name: 'Confirm' }).click();
  await expect(page.getByText(/tag replaced|replaced successfully/i)).toBeVisible({ timeout: 30_000 });
}

export async function expectForbiddenAssignUrl(page: Page, assetId: number): Promise<void> {
  await gotoAppPath(page, `/Assignments/Create?assetId=${assetId}`);
  const body = (await page.locator('body').innerText().catch(() => '')).toLowerCase();
  expect(
    body.includes('forbidden') ||
      body.includes('not authorized') ||
      body.includes('pending approval') ||
      body.includes('do not have permission'),
  ).toBeTruthy();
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