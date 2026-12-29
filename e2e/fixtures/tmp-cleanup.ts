import { expect, Page } from '@playwright/test';
import { gotoAppPath, loginTenant } from './auth';
import { TENANT_NANOSOFT, TENANT_NIS } from './np-mr-helpers';
import { archiveAssetOnDetails } from './np-mr-helpers';
import type { DemoUser } from './users';
import { users } from './users';

type TenantSlug = typeof TENANT_NANOSOFT | typeof TENANT_NIS;

type CleanupTarget = {
  tenant: TenantSlug;
  assetId: number;
};

/** Tracks TMP- assets to archive in finally blocks. */
export class TmpAssetCleanup {
  private readonly targets: CleanupTarget[] = [];

  add(tenant: TenantSlug, assetId: number): void {
    if (assetId > 0) {
      this.targets.push({ tenant, assetId });
    }
  }

  async run(page: Page): Promise<void> {
    for (const target of this.targets) {
      const admin: DemoUser =
        target.tenant === TENANT_NIS ? users.nisCompanyAdmin : users.companyAdmin;
      await loginTenant(page, target.tenant, admin);
      await gotoAppPath(page, `/Assets/Details/${target.assetId}`);
      await archiveAssetOnDetails(page);
      await expect(page.getByText(/Asset archived|not found/i)).toBeVisible({ timeout: 20_000 }).catch(() => {});
    }
  }
}

export async function withTmpCleanup(page: Page, fn: (cleanup: TmpAssetCleanup) => Promise<void>): Promise<void> {
  const cleanup = new TmpAssetCleanup();
  try {
    await fn(cleanup);
  } finally {
    await cleanup.run(page);
  }
}