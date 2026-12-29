import type { Page } from '@playwright/test';
import { gotoAppPath, loginTenant } from './auth';
import { users } from './users';
import { rejectRequisition, searchOpenRequisitionDetails } from './np/workflows';

/** Reject a pending requisition when the UI allows it (no app-wide delete for completed PRs). */
export async function rejectRequisitionByItemIfPending(
  page: Page,
  tenant: 'nanosoft' | 'nis',
  itemText: string,
  reason: string,
): Promise<void> {
  const admin = tenant === 'nis' ? users.nisCompanyAdmin : users.companyAdmin;
  await loginTenant(page, tenant, admin);
  await searchOpenRequisitionDetails(page, itemText);
  const rejectBtn = page.getByRole('button', { name: 'Reject' });
  if (await rejectBtn.isVisible({ timeout: 8000 }).catch(() => false)) {
    await rejectRequisition(page, reason);
    return;
  }
  await gotoAppPath(page, '/PurchaseRequests/Index');
  await page.locator('input[name="search"]').fill(itemText);
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  const row = page.locator('tr', { hasText: itemText });
  if (!(await row.isVisible({ timeout: 5000 }).catch(() => false))) {
    return;
  }
  await row.getByRole('link', { name: 'Details' }).first().click();
  if (await page.getByRole('button', { name: 'Reject' }).isVisible({ timeout: 3000 }).catch(() => false)) {
    await rejectRequisition(page, reason);
  }
}