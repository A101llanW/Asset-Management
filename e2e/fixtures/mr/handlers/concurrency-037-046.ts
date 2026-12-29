import { expect } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  createNanosoftTmp,
  gotoAppPath,
  guardPage,
  resolveAppOrigin,
  selectDropdownOptionContaining,
  users,
  withTmpCleanup,
  W,
} from '../shared-helpers';
import { seededUserIds } from '../../users';

export async function mr037(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { ctx, page: pageB } = await W.newBrowserPage(page);
  guardPage(pageB);
  try {
    await W.loginNanosoft(page, users.companyAdmin);
    await W.submitSimpleRequisition(page, W.tmpLabel('MR-037', 'concurrent'), '1', W.tmpLabel('MR-037', 'concurrent'));
    await W.loginNanosoft(pageB, users.companyAdmin);
    await gotoAppPath(pageB, '/PurchaseRequests/Index');
    await pageB.locator('input[name="search"]').fill(W.tmpLabel('MR-037', 'concurrent'));
    await pageB.locator('.am-list-toolbar button[type="submit"]').click();
    await pageB.locator('tr', { hasText: W.tmpLabel('MR-037', 'concurrent') }).getByRole('link', { name: 'Details' }).click();
    await gotoAppPath(page, '/PurchaseRequests/Index');
    await page.locator('input[name="search"]').fill(W.tmpLabel('MR-037', 'concurrent'));
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await page.locator('tr', { hasText: W.tmpLabel('MR-037', 'concurrent') }).getByRole('link', { name: 'Details' }).click();
    await Promise.all([
      page.getByRole('button', { name: 'Approve stage' }).click(),
      pageB.getByRole('button', { name: 'Approve stage' }).click().catch(() => {}),
    ]);
    const body = (await page.locator('body').innerText()).toLowerCase();
    expect(body.includes('already') || body.includes('no longer pending') || body.includes('recorded')).toBeTruthy();
  } finally {
    await ctx.close();
  }
}

export async function mr038(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { ctx, page: pageB } = await W.newBrowserPage(page);
  try {
    await W.loginNanosoft(page, users.companyAdmin);
    await W.submitSimpleRequisition(page, W.tmpLabel('MR-038', 'race'), '1', W.tmpLabel('MR-038', 'race'));
    await gotoAppPath(page, '/PurchaseRequests/Index');
    await page.locator('input[name="search"]').fill(W.tmpLabel('MR-038', 'race'));
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await page.locator('tr', { hasText: W.tmpLabel('MR-038', 'race') }).getByRole('link', { name: 'Details' }).click();
    const path = page.url().replace(resolveAppOrigin(), '');
    await pageB.goto(`${resolveAppOrigin()}${path}`);
    await Promise.all([
      page.getByRole('button', { name: 'Approve stage' }).click().catch(() => {}),
      pageB.locator('form[action*="Reject"] button').click().catch(() => {}),
    ]);
  } finally {
    await ctx.close();
  }
}

export async function mr039(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    const name = W.tmpLabel('MR-039', String(Date.now()));
    await gotoAppPath(page, '/Assets/Create');
    await page.locator('#AssetName').fill(name);
    await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
    await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
    await page.getByRole('button', { name: 'Create Asset' }).dblclick();
    await expect(page.getByText(/created/i).first()).toBeVisible({ timeout: 30_000 });
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill(name);
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await expect(page.locator('tr', { hasText: name })).toHaveCount(1);
    await page.locator('tr', { hasText: name }).getByRole('link', { name: 'Details' }).click();
    const assetId = Number(page.url().match(/Details\/(\d+)/)?.[1] ?? 0);
    cleanup.add('nanosoft', assetId);
  });
}

export async function mr040(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.departmentHead);
  await gotoAppPath(page, '/PurchaseRequests/Create');
  const label = W.tmpLabel('MR-040', String(Date.now()));
  await page.locator('#ItemDescription').fill(label);
  await page.locator('#Quantity').fill('1');
  await page.locator('#Justification').fill(label);
  await page.getByRole('button', { name: /Submit requisition/i }).dblclick();
  await gotoAppPath(page, '/PurchaseRequests/Index');
  await page.locator('input[name="search"]').fill(label);
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  await expect(page.locator('tr', { hasText: label })).toHaveCount(1);
}

export async function mr041(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { ctx, page: pageB } = await W.newBrowserPage(page);
  try {
    await withTmpCleanup(page, async (cleanup) => {
      const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-041', 'dual-assign');
      await gotoAppPath(page, `/Assignments/Create?assetId=${assetId}`);
      await gotoAppPath(pageB, `/Assignments/Create?assetId=${assetId}`);
      await page.locator('#ToUserId').selectOption(seededUserIds.staff);
      await pageB.locator('#ToUserId').selectOption(seededUserIds.itStaff);
      await Promise.all([
        page.getByRole('button', { name: 'Assign Asset' }).click(),
        pageB.getByRole('button', { name: 'Assign Asset' }).click(),
      ]);
      await W.openAssetDetails(page, assetId);
    });
  } finally {
    await ctx.close();
  }
}

export async function mr042(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-042', 'race');
    await W.assignPermanentToUser(page, seededUserIds.itStaff);
    const { ctx, page: tab2 } = await W.newBrowserPage(page);
    try {
      await gotoAppPath(page, `/Returns/Create?assetId=${assetId}`);
      await gotoAppPath(tab2, `/Transfers/Create?assetId=${assetId}`);
      await Promise.all([
        page.getByRole('button', { name: 'Submit Return' }).click().catch(() => {}),
        tab2.getByRole('button', { name: 'Submit Transfer' }).click().catch(() => {}),
      ]);
    } finally {
      await ctx.close();
    }
  });
}

export async function mr043(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  testInfo?.skip(true, 'Tag rename concurrent apply requires preview state — run on LAN1 with AssetTagRename preview.');
}

export async function mr044(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  testInfo?.skip(true, 'Tag replace vs rename race — run on LAN1 with spare tags configured.');
}

export async function mr045(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  testInfo?.skip(true, 'Duplicate PO receive needs outstanding PO on LAN1.');
}

export async function mr046(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId, tag } = await createNanosoftTmp(page, cleanup, 'MR-046', 'incident');
    await W.staffAssetRequest(page, tag, W.tmpLabel('MR-046', 'need'));
    await W.loginNanosoft(page, users.assetManager);
    await gotoAppPath(page, '/AssetRequests/Index');
    const row = page.locator('tr', { hasText: W.tmpLabel('MR-046', 'need') });
    await row.getByRole('link', { name: 'Details' }).click();
    const { ctx, page: tab2 } = await W.newBrowserPage(page);
    try {
      const path = page.url().replace(resolveAppOrigin(), '');
      await tab2.goto(`${resolveAppOrigin()}${path}`);
      await Promise.all([
        page.getByRole('button', { name: /Approve request/i }).click(),
        tab2.getByRole('button', { name: /Approve request/i }).click().catch(() => {}),
      ]);
    } finally {
      await ctx.close();
    }
    await W.openAssetDetails(page, assetId);
    const desc = W.tmpLabel('MR-046', 'incident-dup');
    await W.reportIncident(page, 'Damage', desc);
    await W.reportIncident(page, 'Damage', desc).catch(() => {});
  });
}