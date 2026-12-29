import { expect, test } from '@playwright/test';
import type { NpMrFixtures } from '../../np-mr-helpers';
import {
  assertDbConsoleReachable,
  createNanosoftTmp,
  expectForbiddenOrDenied,
  expectHttpForbidden,
  expectOrganizationsRedirect,
  expectStopImpersonatingGetRejected,
  gotoAppPath,
  gotoOriginPath,
  guardPage,
  loginNanosoft,
  loginPlatformAdmin,
  openNanosoftOrgOnPlatform,
  postElevateWhilePending,
  resolveAppOrigin,
  tryElevateIntoTenant,
  users,
  withTmpCleanup,
  W,
} from '../shared-helpers';
import { inStoreAssetTags, seededUserIds } from '../../users';

export async function mr013(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginPlatformAdmin(page);
  await gotoOriginPath(page, '/nanosoft/Assets/Index');
  await expectOrganizationsRedirect(page);
  await gotoOriginPath(page, '/nanosoft/Users/Index');
  await expectOrganizationsRedirect(page);
  await gotoOriginPath(page, '/nis/PurchaseRequests/Index');
  await expectOrganizationsRedirect(page);
}

export async function mr014(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.companyAdmin);
  for (const path of ['/Sys/Database', '/Sys/DataConsole', '/DatabaseConsole/Index', '/Platform/Organizations/Index', '/Platform/Users/Index']) {
    await page.goto(`${resolveAppOrigin()}${path}`);
    await expectHttpForbidden(page);
  }
}

export async function mr015(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.assetManager);
  for (const path of ['/Users/Create', '/Roles/Index', '/Settings/Index', '/Settings/AssetTagRename', '/SecurityLogs/Index']) {
    await gotoAppPath(page, path);
    await expectForbiddenOrDenied(page);
  }
}

export async function mr016(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.staff);
  await gotoAppPath(page, `/Assignments/Create?assetId=${inStoreAssetTags[0]}`);
  await expectForbiddenOrDenied(page);
  await gotoAppPath(page, '/RetiredAssets/Index');
  await expectForbiddenOrDenied(page);
}

export async function mr017(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.departmentHead);
  await gotoAppPath(page, `/Users/Details/${seededUserIds.itStaff}`);
  await expectForbiddenOrDenied(page);
  await gotoAppPath(page, `/Users/Edit/${seededUserIds.itStaff}`);
  await expectForbiddenOrDenied(page);
}

export async function mr018(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.departmentHead);
  await gotoAppPath(page, `/Users/Edit/${seededUserIds.staff}`);
  const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
  const adminRoleId = await page.locator('select#RoleId option').filter({ hasText: /Company Admin/i }).first().getAttribute('value');
  expect(token).toBeTruthy();
  if (!adminRoleId) {
    await expectForbiddenOrDenied(page);
    return;
  }
  const response = await page.request.post(`${resolveAppOrigin()}/nanosoft/Users/Edit/${seededUserIds.staff}`, {
    form: {
      __RequestVerificationToken: token ?? '',
      Id: seededUserIds.staff,
      RoleId: adminRoleId,
      Email: users.staff.email,
    },
  });
  expect(response.status()).toBeGreaterThanOrEqual(400);
  const body = (await response.text()).toLowerCase();
  expect(
    body.includes('company admin') ||
      body.includes('permission') ||
      body.includes('forbidden') ||
      body.includes('only company'),
  ).toBeTruthy();
  await loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, `/Users/Edit/${seededUserIds.companyAdmin}`);
  await expectForbiddenOrDenied(page);
}

export async function mr019(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.companyAdmin);
  await gotoAppPath(page, '/Roles/Index');
  const custom = page.locator('a[href*="/Roles/Edit/"]').first();
  if (!(await custom.isVisible({ timeout: 5000 }).catch(() => false))) {
    test.skip(true, 'No custom role to edit for platform-permission tamper test.');
  }
  await custom.click();
  const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
  const roleId = page.url().match(/Edit\/(\d+)/)?.[1] ?? '';
  await page.evaluate(
    async ({ roleId, token }) => {
      const body = new URLSearchParams();
      body.set('__RequestVerificationToken', token ?? '');
      body.set('Id', roleId);
      body.set('Name', 'Platform Admin');
      body.set('IsSystemRole', 'true');
      body.append('PermissionIds', '1');
      await fetch(`/nanosoft/Roles/Edit/${roleId}`, { method: 'POST', body, credentials: 'include' });
    },
    { roleId, token },
  );
  const body = (await page.locator('body').innerText()).toLowerCase();
  expect(
    body.includes('reserved') ||
      body.includes('platform') ||
      body.includes('cannot') ||
      body.includes('permission'),
  ).toBeTruthy();
}

export async function mr020(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await W.loginNanosoft(page, users.departmentHead);
  await W.submitSimpleRequisition(page, W.tmpLabel('MR-020', 'stage'), '1', W.tmpLabel('MR-020', 'stage'));
  const detailsUrl = page.url();
  const reqId = detailsUrl.match(/Details\/(\d+)/)?.[1];
  for (const role of [users.finance, users.auditor] as const) {
    await W.loginNanosoft(page, role);
    if (reqId) {
      await gotoAppPath(page, `/PurchaseRequests/Details/${reqId}`);
      const approve = page.getByRole('button', { name: 'Approve stage' });
      if (await approve.isVisible({ timeout: 3000 }).catch(() => false)) {
        await approve.click();
      } else {
        const token = await page.locator('input[name="__RequestVerificationToken"]').first().getAttribute('value');
        await page.request.post(`${resolveAppOrigin()}/nanosoft/PurchaseRequests/Approve/${reqId}`, {
          form: { __RequestVerificationToken: token ?? '' },
        });
      }
      const txt = (await page.locator('body').innerText()).toLowerCase();
      expect(txt.includes('not the stage approver') || txt.includes('forbidden') || txt.includes('cannot')).toBeTruthy();
    }
  }
}

export async function mr021(f: NpMrFixtures): Promise<void> {
  const { page } = f;
  guardPage(page);
  await loginNanosoft(page, users.procurement);
  await gotoAppPath(page, '/Settings/Index');
  await expectForbiddenOrDenied(page);
  await page.goto(`${resolveAppOrigin()}/Platform/Organizations/Elevate`);
  await expectForbiddenOrDenied(page);
  await page.goto(`${resolveAppOrigin()}/Platform/Organizations/StopImpersonating`);
  await expectForbiddenOrDenied(page);
}

export async function mr022(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const ok = await tryElevateIntoTenant(page, 'nanosoft', testInfo);
  expect(ok, 'MR-022 needs impersonation elevate').toBeTruthy();
  await assertDbConsoleReachable(page, testInfo, ['/Sys/Database', '/Sys/DataConsole', '/DatabaseConsole/Index']);
}

export async function mr023(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  const ok = await tryElevateIntoTenant(page, 'nanosoft', testInfo);
  expect(ok, 'MR-023 needs impersonation elevate on this host').toBeTruthy();
  await gotoAppPath(page, '/Dashboard/Index');
  await expect(page.getByText(/impersonat/i).first()).toBeVisible({ timeout: 15_000 });
  const statusRes = await page.request.get(`${resolveAppOrigin()}/Platform/Organizations/GetMyImpersonationStatus`);
  expect(statusRes.ok()).toBeTruthy();
  const status = (await statusRes.json()) as { secondsLeft?: number; redirectUrl?: string };
  expect(typeof status.secondsLeft).toBe('number');
  expect((status.secondsLeft ?? 0) > 0).toBeTruthy();
  await assertDbConsoleReachable(page, testInfo, ['/Sys/Database']);
  await page.goto(`${resolveAppOrigin()}/Platform/Organizations/StopImpersonating`);
  await gotoAppPath(page, '/Assets/Index');
  const afterStop = (await page.locator('body').innerText()).toLowerCase();
  expect(afterStop.includes('login') || !afterStop.includes('impersonat')).toBeTruthy();
}

export async function mr024(f: NpMrFixtures): Promise<void> {
  const { page, testInfo } = f;
  guardPage(page);
  await openNanosoftOrgOnPlatform(page);
  const requestBtn = page.getByRole('button', { name: /Elevate to Admin \(Request\)/i });
  if (await requestBtn.isVisible({ timeout: 5000 }).catch(() => false)) {
    await requestBtn.click();
    await page.locator('#requestImpersonationModal textarea').fill(W.tmpLabel('MR-024', 'pending elevate'));
    await page.locator('#requestImpersonationModal button[type="submit"]').click();
  }
  const requestId = await page.locator('form[action*="CancelImpersonationRequest"] input[name="requestId"]').first().getAttribute('value');
  if (requestId) {
    await postElevateWhilePending(page, requestId);
  }
  const elevated = await tryElevateIntoTenant(page, 'nanosoft', testInfo);
  expect(elevated, 'MR-024 needs impersonation elevate').toBeTruthy();
  await expectStopImpersonatingGetRejected(page);
}