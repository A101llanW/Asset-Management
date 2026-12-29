import { expect, Page, test } from '@playwright/test';
import {
  gotoAppPath,
  loginTenant,
  parseAssetIdFromUrl,
  selectDropdownOptionContaining,
} from './auth';
import { attachBlockedUrlGuard, tenantUrl } from './app-url';
import type { DemoUser } from './users';

export const TENANT_NANOSOFT = 'nanosoft';
export const TENANT_NIS = 'nis';

export type NpMrFixtures = {
  page: Page;
  context?: import('@playwright/test').BrowserContext;
  testInfo?: import('@playwright/test').TestInfo;
};

export type NpTestDef = {
  id: string;
  title: string;
  run: (f: NpMrFixtures) => Promise<void>;
};

export type MrTestDef = {
  id: string;
  title: string;
  run: (f: NpMrFixtures) => Promise<void>;
};

export function tmpLabel(testId: string, suffix: string): string {
  return `TMP-${testId} ${suffix}`;
}

export function guardPage(page: Page): void {
  attachBlockedUrlGuard(page);
}

export async function loginNanosoft(page: Page, user: DemoUser): Promise<void> {
  guardPage(page);
  await loginTenant(page, TENANT_NANOSOFT, user);
}

export async function loginNis(page: Page, user: DemoUser): Promise<void> {
  guardPage(page);
  await loginTenant(page, TENANT_NIS, user);
}

export async function gotoNanosoft(page: Page, path: string): Promise<void> {
  guardPage(page);
  await page.goto(tenantUrl(TENANT_NANOSOFT, path));
}

export async function gotoNis(page: Page, path: string): Promise<void> {
  guardPage(page);
  await page.goto(tenantUrl(TENANT_NIS, path));
}

export async function expectNotFoundOrForbidden(page: Page): Promise<void> {
  const body = page.locator('body');
  const text = (await body.innerText().catch(() => '')).toLowerCase();
  const url = page.url();
  if (url.includes('/Account/Login')) {
    return;
  }
  expect(
    text.includes('not found') ||
      text.includes('forbidden') ||
      text.includes('outside your department') ||
      text.includes('was not found') ||
      page.url().includes(TENANT_NANOSOFT),
  ).toBeTruthy();
}

export async function expectOwnTenantRedirect(page: Page, tenant: string): Promise<void> {
  await expect(page).toHaveURL(new RegExp(`/${tenant}/`, 'i'));
}

/** Skip (not fail) when DatabaseConsoleAllowedIps blocks this runner. */
export async function openDatabaseConsolePath(
  page: Page,
  path: string,
  testInfo: import('@playwright/test').TestInfo,
): Promise<'ok' | 'skipped'> {
  guardPage(page);
  const target = path.startsWith('/') ? `${resolveAppOrigin()}${path}` : `${resolveAppOrigin()}/${path}`;
  const response = await page.goto(target);
  const status = response?.status() ?? 0;
  const body = (await page.locator('body').innerText().catch(() => '')).toLowerCase();
  if (
    status === 403 ||
    body.includes('database console is restricted') ||
    body.includes('not allowed from your ip') ||
    body.includes('ip address') && body.includes('console')
  ) {
    testInfo.skip(true, 'Database console refused this IP (DatabaseConsoleAllowedIps).');
    return 'skipped';
  }
  return 'ok';
}

function resolveAppOrigin(): string {
  const fromEnv = (process.env.E2E_BASE_URL ?? '').trim();
  if (fromEnv) {
    try {
      const parsed = new URL(fromEnv.endsWith('/') ? fromEnv : `${fromEnv}/`);
      return `${parsed.protocol}//${parsed.host}`;
    } catch {
      // fall through
    }
  }
  const port = (process.env.E2E_PORT ?? '').trim() || '8080';
  return `http://localhost:${port}`;
}

export async function createInStoreAsset(
  page: Page,
  options: {
    testId: string;
    assetName: string;
    serialNumber?: string;
    categoryContains?: string;
    typeContains?: string;
  },
): Promise<{ assetId: number; tag: string }> {
  await gotoAppPath(page, '/Assets/Create');
  await page.locator('#AssetName').fill(options.assetName);
  if (options.serialNumber) {
    await page.locator('#SerialNumber').fill(options.serialNumber);
  }
  await selectDropdownOptionContaining(page, 'CategoryId', options.categoryContains ?? 'IT Equipment');
  await selectDropdownOptionContaining(page, 'AssetTypeId', options.typeContains ?? 'Laptop');
  await page.getByRole('button', { name: 'Create Asset' }).click();
  await expect(page.getByText(/Asset created|created successfully/i)).toBeVisible({ timeout: 30_000 });
  const assetId = parseAssetIdFromUrl(page.url());
  const tagBlock = await page.locator('text=Asset tag:').locator('..').textContent();
  const tagMatch = tagBlock?.match(/[A-Z0-9]+-[A-Z0-9]+-\d+/i);
  const tag = tagMatch?.[0] ?? '';
  return { assetId, tag };
}

export async function archiveAssetOnDetails(page: Page): Promise<void> {
  const deleteBtn = page.getByRole('button', { name: /^Delete$/i });
  if (await deleteBtn.isVisible({ timeout: 3000 }).catch(() => false)) {
    await deleteBtn.click();
    const confirm = page.getByRole('button', { name: /^Delete$/i }).last();
    if (await confirm.isVisible({ timeout: 2000 }).catch(() => false)) {
      await confirm.click();
    }
    await expect(page.getByText(/Asset archived/i)).toBeVisible({ timeout: 15_000 });
  }
}

export async function searchAndOpenAssetByName(page: Page, assetName: string): Promise<void> {
  await gotoAppPath(page, '/Assets/Index');
  await page.locator('input[name="Search"]').fill(assetName);
  await page.locator('.am-list-toolbar button[type="submit"]').click();
  const row = page.locator('tr', { has: page.getByRole('cell', { name: assetName, exact: true }) });
  await expect(row).toBeVisible({ timeout: 20_000 });
  await row.getByRole('link', { name: 'Details' }).click();
}

export function registerGapFixme(testId: 'NP-052' | 'NP-065' | 'NP-066', title: string, body: () => Promise<void>): void {
  test.fixme(`${testId} ${title}`, async ({ page }) => {
    // Feature not implemented in application at design commit 7c3db85 — spec written for when it ships.
    guardPage(page);
    await body();
  });
}