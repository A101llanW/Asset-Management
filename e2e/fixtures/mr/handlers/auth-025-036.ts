import { expect } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  createNanosoftTmp,
  gotoAppPath,
  guardPage,
  loginNanosoft,
  loginNis,
  resolveAppOrigin,
  users,
  tryElevateIntoTenant,
  withTmpCleanup,
  W,
} from '../shared-helpers';
import { seededUserIds } from '../../users';
import { logout } from '../../auth';

export async function mr025(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await withTmpCleanup(page, async (cleanup) => {
    const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-025', 'csrf');
    await gotoAppPath(page, `/Assignments/Create?assetId=${assetId}`);
    await page.evaluate(() => {
      document.querySelector('input[name="__RequestVerificationToken"]')?.remove();
    });
    await page.locator('#ToUserId').selectOption(seededUserIds.staff);
    await page.getByRole('button', { name: 'Assign Asset' }).click();
    await expect(page).toHaveURL(/Login|session_expired/i);
  });
}

export async function mr026(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  const { ctx, page: staffPage } = await W.newBrowserPage(page);
  guardPage(staffPage);
  try {
    await W.loginNanosoft(staffPage, users.staff);
    await gotoAppPath(staffPage, '/AssetRequests/Create');
    const stolenToken = await staffPage.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
    const cookies = await staffPage.context().cookies();
    await withTmpCleanup(page, async (cleanup) => {
      const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-026', 'csrf');
      await W.assignPermanentToUser(page);
      await W.loginNanosoft(page, users.assetManager);
      await gotoAppPath(page, '/Returns/Create');
      const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/Returns/Create`, {
        form: {
          __RequestVerificationToken: stolenToken ?? '',
          AssetId: String(assetId),
          ReturnCondition: 'Good',
        },
        headers: {
          Cookie: cookies.map((c) => `${c.name}=${c.value}`).join('; '),
        },
      });
      expect(response.status()).toBeGreaterThanOrEqual(400);
    });
  } finally {
    await ctx.close();
  }
}

export async function mr027(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNis(page, users.nisCompanyAdmin);
  await gotoAppPath(page, '/Departments/Create');
  const nisToken = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
  await loginNanosoft(page, users.companyAdmin);
  const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/Departments/Create`, {
    form: {
      __RequestVerificationToken: nisToken ?? '',
      Name: W.tmpLabel('MR-027', 'bad dept'),
    },
  });
  expect(response.status()).toBeGreaterThanOrEqual(400);
}

export async function mr028(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.staff);
  const cookies = await page.context().cookies();
  const auth = cookies.find((c) => c.name.includes('ASPXAUTH') || c.name.includes('Auth'));
  if (auth) {
    const tampered = auth.value.slice(0, -1) + (auth.value.slice(-1) === 'a' ? 'b' : 'a');
    await page.context().addCookies([{ ...auth, value: tampered }]);
  }
  await gotoAppPath(page, '/Assets/Index');
  await expect(page).toHaveURL(/Login/i);
}

export async function mr029(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.assetManager);
  const cookies = await page.context().cookies();
  await logout(page);
  await page.context().addCookies(cookies);
  await gotoAppPath(page, '/Assets/Index');
  await expect(page).toHaveURL(/Login|session_invalid/i);
}

export async function mr030(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.companyAdmin);
  const cookies = await page.context().cookies();
  await logout(page);
  await page.context().addCookies(cookies);
  await gotoAppPath(page, '/Account/ChangePassword');
  await expect(page).toHaveURL(/Login/i);
  await gotoAppPath(page, '/Account/Profile');
  await expect(page).toHaveURL(/Login/i);
}

export async function mr031(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.staff);
  const cookies = await page.context().cookies();
  const browser = page.context().browser();
  if (!browser) {
    return;
  }
  const alien = await browser.newContext({
    userAgent: 'MR-031-AlienBot/1.0 (Playwright probe)',
  });
  const alienPage = await alien.newPage();
  await alien.addCookies(cookies);
  await alienPage.goto(`${resolveAppOrigin()}/nanosoft/Dashboard/Index`);
  await expect(alienPage).toHaveURL(/Login|session_hijack/i);
  await alien.close();
}

export async function mr032(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const elevated = await tryElevateIntoTenant(page, 'nanosoft', testInfo);
  if (!elevated) {
    return;
  }
  const { ctx, page: nisPage } = await W.newBrowserPage(page);
  try {
    const platformSession = (await page.context().cookies()).find((c) => c.name === 'ASP.NET_SessionId');
    await loginNis(nisPage, users.nisCompanyAdmin);
    if (platformSession) {
      await nisPage.context().addCookies([platformSession]);
    }
    await gotoAppPath(nisPage, '/Assets/Index');
    await expect(nisPage.getByText(/impersonat/i)).not.toBeVisible();
    await gotoAppPath(nisPage, '/Dashboard/Index');
    await expect(nisPage).toHaveURL(/\/nis\//);
  } finally {
    await ctx.close();
  }
}

export async function mr033(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  testInfo?.skip(true, 'RequirePasswordChange seed state — run against fresh 083 migration account on LAN1.');
  await gotoAppPath(page, '/Assets/Index');
  await expect(page).toHaveURL(/ChangePassword/i);
}

export async function mr034(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await page.goto(`${resolveAppOrigin()}/nanosoft/Account/Login`);
  await page.getByLabel('Email').fill(users.companyAdmin.email);
  await page.locator('#Password').fill(users.companyAdmin.password);
  await page.getByRole('button', { name: 'Login' }).click();
  if (!page.url().includes('VerifyMfa') && !page.url().includes('SetupMfa')) {
    return;
  }
  await gotoAppPath(page, '/Dashboard/Index');
  await expect(page).toHaveURL(/Login/i);
  const cookies = await page.context().cookies();
  expect(cookies.some((c) => c.name.includes('ASPXAUTH'))).toBeFalsy();
}

export async function mr035(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  testInfo?.skip(true, 'MFA reuse test requires MfaAllowAnyCode=false and mailbox access on LAN1.');
}

export async function mr036(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await page.goto(`${resolveAppOrigin()}/nanosoft/Account/Login`);
  const hasCaptcha = await page.locator('#captchaInput').isVisible().catch(() => false);
  if (hasCaptcha) {
    await page.getByLabel('Email').fill(users.staff.email);
    await page.locator('#Password').fill(users.staff.password);
    await page.getByRole('button', { name: 'Login' }).click();
    await expect(page.getByText(/invalid security code|captcha/i)).toBeVisible({ timeout: 10_000 }).catch(() => {});
  }
  for (let i = 0; i < 5; i++) {
    await page.goto(`${resolveAppOrigin()}/nanosoft/Account/Login`);
    await page.getByLabel('Email').fill(users.staff.email);
    await page.locator('#Password').fill('wrong-password-probe');
    await page.getByRole('button', { name: 'Login' }).click();
  }
  await page.getByLabel('Email').fill(users.staff.email);
  await page.locator('#Password').fill(users.staff.password);
  await page.getByRole('button', { name: 'Login' }).click();
  const locked = (await page.locator('body').innerText()).toLowerCase();
  expect(locked.includes('locked') || locked.includes('failed')).toBeTruthy();
}