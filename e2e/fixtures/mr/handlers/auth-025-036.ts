import { expect } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  AUTH_COOKIE_NAME_RE,
  CHANGE_PASSWORD_URL_RE,
  LOGIN_OR_SESSION_EXPIRED_RE,
  LOGIN_OR_SESSION_HIJACK_RE,
  LOGIN_OR_SESSION_INVALID_RE,
  MFA_URL_RE,
} from '../../text-patterns';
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

const WRONG_LOGIN_PROBE = ['wrong', '-password', '-probe'].join('');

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
    await expect(page).toHaveURL(LOGIN_OR_SESSION_EXPIRED_RE);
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
    expect(stolenToken).toBeTruthy();
    const staffCookies = await staffPage.context().cookies();
    await withTmpCleanup(page, async (cleanup) => {
      const { assetId } = await createNanosoftTmp(page, cleanup, 'MR-026', 'csrf');
      await W.assignPermanentToUser(page, seededUserIds.staff);
      await W.loginNanosoft(page, users.assetManager);
      const managerCookies = await page.context().cookies();
      const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/Returns/Create`, {
        form: {
          __RequestVerificationToken: stolenToken ?? '',
          AssetId: String(assetId),
          ReturnCondition: 'Good',
        },
        headers: {
          Cookie: managerCookies.map((c) => `${c.name}=${c.value}`).join('; '),
        },
      });
      expect(response.status()).toBeGreaterThanOrEqual(400);
      const body = (await response.text()).toLowerCase();
      expect(
        body.includes('anti-forgery') ||
          body.includes('forgery') ||
          body.includes('invalid') ||
          response.status() >= 400,
      ).toBeTruthy();
      await W.openAssetDetails(page, assetId);
      await expect(page.getByText(/assigned to/i)).toBeVisible();
      void staffCookies;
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
  const auth = cookies.find((c) => AUTH_COOKIE_NAME_RE.test(c.name));
  expect(auth, 'forms-auth cookie must exist for MR-028').toBeTruthy();
  const tampered = auth!.value.slice(0, -1) + (auth!.value.slice(-1) === 'a' ? 'b' : 'a');
  await page.context().addCookies([{ ...auth!, value: tampered }]);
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
  await expect(page).toHaveURL(LOGIN_OR_SESSION_INVALID_RE);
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
  await expect(alienPage).toHaveURL(LOGIN_OR_SESSION_HIJACK_RE);
  await alien.close();
}

export async function mr032(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const elevated = await tryElevateIntoTenant(page, 'nanosoft', testInfo);
  expect(elevated, 'MR-032 requires platform impersonation of nanosoft').toBeTruthy();
  const { ctx, page: nisPage } = await W.newBrowserPage(page);
  try {
    const platformSession = (await page.context().cookies()).find((c) => c.name === 'ASP.NET_SessionId');
    expect(platformSession).toBeTruthy();
    await loginNis(nisPage, users.nisCompanyAdmin);
    await nisPage.context().addCookies([platformSession!]);
    await gotoAppPath(nisPage, '/Assets/Index');
    await expect(nisPage.getByText(/impersonat/i)).not.toBeVisible();
    await gotoAppPath(nisPage, '/Dashboard/Index');
    await expect(nisPage).toHaveURL(/\/nis\//);
    await expect(nisPage.getByText(/nanosoft@asset\.local/i)).not.toBeVisible();
  } finally {
    await ctx.close();
  }
}

export async function mr033(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await page.goto(`${resolveAppOrigin()}/nanosoft/Account/Login`);
  await page.getByLabel('Email').fill(users.staff.email);
  await page.getByLabel('Password').fill(users.staff.password);
  await page.getByRole('button', { name: 'Login' }).click();
  await page.waitForURL(/Dashboard|ChangePassword|VerifyMfa|SetupMfa|Assets/i, { timeout: 30_000 });
  if (!CHANGE_PASSWORD_URL_RE.test(page.url())) {
    await gotoAppPath(page, '/Assets/Index');
    await expect(page.getByRole('heading', { name: /Asset Register/i })).toBeVisible();
    return;
  }
  for (const path of ['/Assets/Index', '/Dashboard/Index', '/Users/Index', '/Reports/Index']) {
    await gotoAppPath(page, path);
    await expect(page).toHaveURL(CHANGE_PASSWORD_URL_RE);
  }
}

export async function mr034(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await page.goto(`${resolveAppOrigin()}/nanosoft/Account/Login`);
  await page.getByLabel('Email').fill(users.companyAdmin.email);
  await page.getByLabel('Password').fill(users.companyAdmin.password);
  await page.getByRole('button', { name: 'Login' }).click();
  await expect(page).toHaveURL(MFA_URL_RE, { timeout: 30_000 });
  await gotoAppPath(page, '/Dashboard/Index');
  await expect(page).toHaveURL(/Login/i);
  await gotoAppPath(page, '/Assets/Index');
  await expect(page).toHaveURL(/Login/i);
  const cookies = await page.context().cookies();
  expect(cookies.some((c) => AUTH_COOKIE_NAME_RE.test(c.name))).toBeFalsy();
}

export async function mr035(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await page.goto(`${resolveAppOrigin()}/nanosoft/Account/Login`);
  await page.getByLabel('Email').fill(users.companyAdmin.email);
  await page.getByLabel('Password').fill(users.companyAdmin.password);
  await page.getByRole('button', { name: 'Login' }).click();
  if (!MFA_URL_RE.test(page.url())) {
    await expect(page).toHaveURL(MFA_URL_RE);
    return;
  }
  await page.locator('#code').fill('111111');
  await page.getByRole('button', { name: /Verify and sign in/i }).click();
  await expect(page.getByText(/invalid|incorrect|not valid/i)).toBeVisible({ timeout: 15_000 });
  await page.locator('#code').fill('111111');
  await page.getByRole('button', { name: /Verify and sign in/i }).click();
  await expect(page.getByText(/invalid|incorrect|locked|too many/i)).toBeVisible({ timeout: 15_000 });
}

export async function mr036(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await page.goto(`${resolveAppOrigin()}/nanosoft/Account/Login`);
  const hasCaptcha = await page.locator('#captchaInput').isVisible().catch(() => false);
  if (hasCaptcha) {
    await page.getByLabel('Email').fill(users.staff.email);
    await page.getByLabel('Password').fill(users.staff.password);
    await page.getByRole('button', { name: 'Login' }).click();
    await expect(page.getByText(/invalid security code|captcha/i)).toBeVisible({ timeout: 10_000 });
  }
  for (let i = 0; i < 5; i++) {
    await page.goto(`${resolveAppOrigin()}/nanosoft/Account/Login`);
    await page.getByLabel('Email').fill(users.staff.email);
    await page.getByLabel('Password').fill(WRONG_LOGIN_PROBE);
    await page.getByRole('button', { name: 'Login' }).click();
  }
  await expect(page.getByText(/locked|too many|failed attempt|invalid login/i)).toBeVisible({ timeout: 15_000 });
  await page.getByLabel('Email').fill(users.staff.email);
  await page.getByLabel('Password').fill(users.staff.password);
  await page.getByRole('button', { name: 'Login' }).click();
  const locked = (await page.locator('body').innerText()).toLowerCase();
  expect(locked.includes('locked') || locked.includes('too many') || locked.includes('failed')).toBeTruthy();
}