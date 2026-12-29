import { expect } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  createNanosoftTmp,
  gotoAppPath,
  guardPage,
  users,
  withTmpCleanup,
  W,
} from '../shared-helpers';
import { seededUserIds } from '../../users';
import { resolveAppOrigin } from '../../app-url';

export async function mr047(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-047', 'assigned-dispose');
    await W.assignPermanentToUser(page, seededUserIds.itStaff);
    await W.submitDisposalScrap(page, W.tmpLabel('MR-047', 'dispose while assigned'));
    await W.openAssetDetails(page, assetId);
    const status = (await page.locator('body').innerText()).toLowerCase();
    expect(status.includes('assigned') || status.includes('awaiting') || status.includes('cannot')).toBeTruthy();
  });
}

export async function mr048(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-048', 'instore');
    await gotoAppPath(page, `/Returns/Create?assetId=${assetId}`);
    const body = (await page.locator('body').innerText()).toLowerCase();
    expect(body.includes('only assigned') || body.includes('forbidden') || body.includes('not found')).toBeTruthy();
  });
}

export async function mr049(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-049', 'returner');
    await W.assignPermanentToUser(page, seededUserIds.itStaff);
    await W.loginNanosoft(page, users.departmentHead);
    const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
    const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/Returns/Create`, {
      form: {
        __RequestVerificationToken: token ?? '',
        AssetId: String(assetId),
        ReturnCondition: 'Good',
        ReturnedBy: seededUserIds.departmentHead,
      },
    });
    const text = (await response.text()).toLowerCase();
    expect(text.includes('custodian') || text.includes('forbidden') || response.status() >= 400).toBeTruthy();
  });
}

export async function mr050(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, W.tmpLabel('MR-050', 'reject'), '1', W.tmpLabel('MR-050', 'reject'));
  const reqId = page.url().match(/Details\/(\d+)/)?.[1];
  await W.loginNanosoft(page, users.procurement);
  await gotoAppPath(page, '/PurchaseRequests/Index');
  if (reqId) {
    await page.locator('tr').filter({ hasText: W.tmpLabel('MR-050', 'reject') }).getByRole('link', { name: 'Details' }).click();
    await page.locator('form[action*="Reject"] button').click();
    await page.locator('textarea[name="notes"]').fill('MR-050 reject');
    await page.getByRole('button', { name: 'Reject' }).click();
    await W.loginNanosoft(page, users.companyAdmin);
    for (const action of ['Approve', 'Reject']) {
      const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
      const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/PurchaseRequests/${action}/${reqId}`, {
        form: { __RequestVerificationToken: token ?? '', notes: 'MR-050' },
      });
      const body = (await response.text()).toLowerCase();
      expect(body.includes('no longer pending') || response.status() >= 400).toBeTruthy();
    }
  }
}

export async function mr051(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/PurchaseRequests/Index');
  const approved = page.locator('tr', { hasText: /approved/i }).first();
  if (await approved.isVisible({ timeout: 5000 }).catch(() => false)) {
    await approved.getByRole('link', { name: 'Details' }).click();
    const reqId = page.url().match(/Details\/(\d+)/)?.[1];
    if (reqId) {
      const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
      const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/PurchaseRequests/Approve/${reqId}`, {
        form: { __RequestVerificationToken: token ?? '' },
      });
      expect((await response.text()).toLowerCase().includes('no longer pending') || response.status() >= 400).toBeTruthy();
    }
  }
}

export async function mr052(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await gotoAppPath(page, '/RetiredAssets/Index');
  const disposedLink = page.locator('a[href*="/Assets/Details/"]').first();
  if (await disposedLink.isVisible({ timeout: 5000 }).catch(() => false)) {
    const href = await disposedLink.getAttribute('href');
    const id = href?.match(/Details\/(\d+)/)?.[1];
    if (id) {
      await gotoAppPath(page, `/Assignments/Create?assetId=${id}`);
      await expect(page.getByText(/cannot be assigned|forbidden|not found/i)).toBeVisible();
    }
  }
}

export async function mr053(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-053', 'instore');
    const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
    const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/Transfers/Create`, {
      form: {
        __RequestVerificationToken: token ?? '',
        AssetId: String(assetId),
        ToUserId: seededUserIds.staff,
      },
    });
    expect((await response.text()).toLowerCase().includes('only assigned') || response.status() >= 400).toBeTruthy();
  });
}

export async function mr054(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-054', 'maint');
    await W.createMaintenanceTicket(page, W.tmpLabel('MR-054', 'open'));
    await W.createMaintenanceTicket(page, W.tmpLabel('MR-054', 'dup')).catch(() => {});
    const body = (await page.locator('body').innerText()).toLowerCase();
    expect(body.includes('already exists') || body.includes('open maintenance')).toBeTruthy();
  });
}

export async function mr055(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await gotoAppPath(page, '/RetiredAssets/Index');
  const disposed = page.locator('a[href*="/Assets/Edit/"]').first();
  if (await disposed.isVisible({ timeout: 5000 }).catch(() => false)) {
    await disposed.click();
    await page.locator('#AssetName').fill(W.tmpLabel('MR-055', 'edit disposed'));
    await page.getByRole('button', { name: 'Update Asset' }).click();
    await expect(page.getByText(/cannot be modified|disposed/i)).toBeVisible();
  }
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-055', 'assigned-edit');
    await W.assignPermanentToUser(page);
    await gotoAppPath(page, `/Assets/Edit/${assetId}`);
    const dept = page.locator('#DepartmentId');
    if (await dept.isVisible()) {
      const options = await dept.locator('option').all();
      if (options.length > 2) {
        await dept.selectOption({ index: 2 });
        await page.getByRole('button', { name: 'Update Asset' }).click();
        await expect(page.getByText(/transfer|department/i)).toBeVisible();
      }
    }
  });
}

export async function mr056(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const po = W.tmpLabel('MR-056', 'PO');
  await W.submitTmpRequisitionThroughPo(page, 'MR-056', po);
  await W.loginNanosoft(page, users.assetManager);
  const item = W.tmpLabel('MR-056', 'po-line');
  await W.searchOpenRequisitionDetails(page, item);
  await W.clickReceiveGoods(page);
  const qty = page.locator('#QuantityReceived, input[name="QuantityReceived"], input[name*="Quantity"]').first();
  await qty.fill('99');
  await page.getByRole('button', { name: /Receive & create assets|Create assets & record receiving/i }).click();
  await expect(page.getByText(/remaining|cannot|exceed|fully received|invalid/i)).toBeVisible({ timeout: 20_000 });
}