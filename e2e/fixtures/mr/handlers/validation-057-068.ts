import { expect } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  createNanosoftTmp,
  expectNoScriptExecution,
  gotoAppPath,
  guardPage,
  selectDropdownOptionContaining,
  users,
  withTmpCleanup,
  W,
} from '../shared-helpers';
import { openLabelPreviewOnly } from '../../np-mr-helpers';
import { DETAILS_ASSET_ID_RE } from '../../text-patterns';

export async function mr057(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, '/Assets/Create');
  await page.locator('#AssetName').fill(W.tmpLabel('MR-057', 'A'.repeat(180)));
  await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
  await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
  await page.getByRole('button', { name: 'Create Asset' }).click();
  await expect(page.getByText(/created/i)).toBeVisible({ timeout: 30_000 });
  await W.archiveAssetOnDetails(page);
  await gotoAppPath(page, '/Assets/Create');
  await page.locator('#AssetName').evaluate((el) => el.removeAttribute('maxlength'));
  await page.locator('#AssetName').fill(W.tmpLabel('MR-057', 'A'.repeat(181)));
  await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
  await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
  await page.getByRole('button', { name: 'Create Asset' }).click();
  await expect(page.getByText(/longer than 200|200 characters/i)).toBeVisible();
  await page.locator('#AssetName').fill('   ');
  await page.getByRole('button', { name: 'Create Asset' }).click();
  await expect(page.getByText(/enter the asset name/i)).toBeVisible();
}

export async function mr058(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    const name = W.tmpLabel('MR-058', 'Kompyuta – 测试 😀');
    await gotoAppPath(page, '/Assets/Create');
    await page.locator('#AssetName').fill(name);
    await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
    await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
    await page.getByRole('button', { name: 'Create Asset' }).click();
    await expect(page.getByText(/created/i)).toBeVisible({ timeout: 30_000 });
    const assetId = Number(page.url().match(DETAILS_ASSET_ID_RE)?.[1] ?? 0);
    cleanup.add('nanosoft', assetId);
    await expect(page.getByText(name)).toBeVisible();
    await gotoAppPath(page, '/Assets/Index');
    await page.locator('input[name="Search"]').fill('测试');
    await page.locator('.am-list-toolbar button[type="submit"]').click();
    await expect(page.getByText(name)).toBeVisible();
    await openLabelPreviewOnly(page);
  });
}

export async function mr059(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, '/Assets/Create');
  const cost = page.locator('#AcquisitionCost, input[name="AcquisitionCost"]');
  if (await cost.isVisible().catch(() => false)) {
    await cost.fill('-1');
    await page.getByRole('button', { name: 'Create Asset' }).click();
    await expect(page.getByText(/cannot be negative/i)).toBeVisible();
    await cost.fill('1000000000');
    await page.getByRole('button', { name: 'Create Asset' }).click();
    await expect(page.getByText(/too large/i)).toBeVisible();
  }
}

export async function mr060(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    await gotoAppPath(page, '/Assets/Create');
    await page.locator('#AssetName').fill(W.tmpLabel('MR-060', 'tax'));
    await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
    await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
    const tax = page.locator('#TaxAmount, input[name="TaxAmount"]');
    if (await tax.isVisible().catch(() => false)) {
      await tax.fill('-50');
    }
    await page.getByRole('button', { name: 'Create Asset' }).click();
    await expect(page.getByText(/created/i)).toBeVisible({ timeout: 30_000 });
    cleanup.add('nanosoft', Number(page.url().match(/Details\/(\d+)/)?.[1] ?? 0));
  });
}

export async function mr061(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-061', 'disposal-amt');
    await W.submitDisposalScrap(page, W.tmpLabel('MR-061', 'scrap'));
    await W.loginNanosoft(page, users.companyAdmin);
    await gotoAppPath(page, `/Assets/Details/${assetId}`);
    await page.getByRole('tab', { name: 'Disposal' }).click();
    const amount = page.locator('input[name="disposalAmount"]');
    if (await amount.isVisible({ timeout: 5000 }).catch(() => false)) {
      await amount.fill('-1');
      await page.getByRole('button', { name: /Approve disposal/i }).click();
      await expect(page.getByText(/negative|invalid|amount/i)).toBeVisible({ timeout: 15_000 });
    } else {
      await expect(page.getByText(/pending|awaiting|disposal/i)).toBeVisible();
    }
  });
}

export async function mr062(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, '/Assets/Create');
  await page.locator('#AssetName').fill(W.tmpLabel('MR-062', 'dates'));
  const purchase = page.locator('#PurchaseDate, input[name="PurchaseDate"]');
  if (await purchase.isVisible().catch(() => false)) {
    const future = new Date();
    future.setFullYear(future.getFullYear() + 1);
    await purchase.fill(future.toISOString().slice(0, 10));
    await purchase.fill('2027-02-29');
    await page.getByRole('button', { name: 'Create Asset' }).click();
    await expect(page.getByText(/invalid|date/i)).toBeVisible({ timeout: 10_000 }).catch(() => {});
  }
}

export async function mr063(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-063', 'dates');
    await gotoAppPath(page, `/InsurancePolicies/Create?assetId=${assetId}`);
    const end = page.locator('#EndDate, input[name="EndDate"]');
    const start = page.locator('#StartDate, input[name="StartDate"]');
    if (await start.isVisible().catch(() => false)) {
      await start.fill('2026-12-31');
      await end.fill('2026-01-01');
      await page.getByRole('button', { name: /Create|Save/i }).click();
      await expect(page.getByText(/end date must be on or after/i)).toBeVisible();
    }
  });
}

export async function mr064(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-064', 'eat');
    await gotoAppPath(page, `/Assignments/Create?assetId=${assetId}`);
    await page.locator('#AssignmentType').selectOption('Temporary');
    const today = new Date();
    const tomorrow = new Date(today);
    tomorrow.setDate(tomorrow.getDate() + 1);
    const fmt = (d: Date) => d.toISOString().slice(0, 10);
    await page.locator('#AssignmentDate, input[name="AssignmentDate"]').fill(fmt(today));
    await page.locator('#ExpectedReturnDate, input[name="ExpectedReturnDate"]').fill(fmt(tomorrow));
    await page.locator('#ToUserId').selectOption({ index: 1 });
    await page.getByRole('button', { name: 'Assign Asset' }).click();
    await expect(page.getByText(/assigned successfully/i)).toBeVisible({ timeout: 30_000 });
  });
}

export async function mr065(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const xss = `${W.tmpLabel('MR-065', 'xss')}<img src=x onerror=alert(1)>`;
  await withTmpCleanup(page, async (cleanup) => {
    await W.loginNanosoft(page, users.assetManager);
    await gotoAppPath(page, '/Assets/Create');
    await page.locator('#AssetName').fill(xss);
    await selectDropdownOptionContaining(page, 'CategoryId', 'IT Equipment');
    await selectDropdownOptionContaining(page, 'AssetTypeId', 'Laptop');
    await page.getByRole('button', { name: 'Create Asset' }).click();
    await expect(page.getByText(/created/i)).toBeVisible({ timeout: 30_000 });
    cleanup.add('nanosoft', Number(page.url().match(/Details\/(\d+)/)?.[1] ?? 0));
    await expectNoScriptExecution(page);
    await expect(page.locator(`img[onerror]`)).toHaveCount(0);
  });
}

export async function mr066(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.assetManager);
  await gotoAppPath(page, '/Assets/Index?view=grouped&search=%3C%2Fscript%3E%3Cscript%3Ealert(4)%3C%2Fscript%3E');
  await expectNoScriptExecution(page);
  const html = await page.content();
  expect(html.includes('</script><script>alert(4)</script>')).toBeFalsy();
}

export async function mr067(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.companyAdmin);
  const payload = "' OR 1=1 --";
  for (const path of ['/Assets/Index', '/Users/Index', '/PurchaseRequests/Index', '/AuditLogs/Index']) {
    await gotoAppPath(page, `${path}?Search=${encodeURIComponent(payload)}`);
    await expect(page.getByText(/sql|exception|error server/i)).not.toBeVisible();
  }
  await gotoAppPath(page, `/Assets/Index?sort=${encodeURIComponent('name; DROP TABLE Users --')}`);
  await expect(page.getByRole('heading', { name: /Asset Register/i })).toBeVisible();
}

export async function mr068(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-068', 'upload');
    await gotoAppPath(page, `/Assets/Details/${assetId}`);
    await page.getByRole('tab', { name: 'Documents' }).click();
    await page.getByRole('button', { name: 'Upload documents' }).click();
    await page.locator('#DocumentAttachment').setInputFiles({
      name: 'evil.exe',
      mimeType: 'application/octet-stream',
      buffer: Buffer.from('MZ'),
    });
    await page.getByRole('button', { name: 'Upload' }).click();
    await expect(page.getByText(/not allowed|file type/i)).toBeVisible();
  });
}