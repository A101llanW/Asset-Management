import { test } from '@playwright/test';
import { resolveAppOrigin } from './app-url';

function isLocalAppOrigin(): boolean {
  try {
    const host = new URL(`${resolveAppOrigin()}/`).hostname.toLowerCase();
    return host === 'localhost' || host === '127.0.0.1' || host === '::1';
  } catch {
    return false;
  }
}

/**
 * NP/MR design-pack specs must not run a destructive DB reset against a remote LAN target.
 * Set E2E_SKIP_GLOBAL_SETUP=1 when pointing at shared environments, or use a local base URL.
 */
export function installNpMrSuiteGuard(): void {
  test.beforeAll(() => {
    const skipGlobal = (process.env.E2E_SKIP_GLOBAL_SETUP ?? '').trim() === '1';
    if (skipGlobal || isLocalAppOrigin()) {
      return;
    }
    throw new Error(
      'NP/MR specs refused to run: set E2E_SKIP_GLOBAL_SETUP=1 when E2E_BASE_URL is not localhost, ' +
        'so global-setup does not invoke Reset-E2eDatabase.ps1 against a shared server.',
    );
  });
}