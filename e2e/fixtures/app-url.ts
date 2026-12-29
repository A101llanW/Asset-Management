/** Application origin (scheme + host + port) without tenant path. */
export function resolveAppOrigin(): string {
  const fromEnv = (process.env.E2E_BASE_URL ?? '').trim();
  if (fromEnv) {
    try {
      const withSlash = fromEnv.endsWith('/') ? fromEnv : `${fromEnv}/`;
      const parsed = new URL(withSlash);
      return `${parsed.protocol}//${parsed.host}`;
    } catch {
      // fall through
    }
  }
  const port = (process.env.E2E_PORT ?? '').trim() || '8080';
  return `http://localhost:${port}`;
}

export function tenantUrl(tenant: string, path: string): string {
  const origin = resolveAppOrigin();
  const normalized = path.startsWith('/') ? path : `/${path}`;
  return `${origin}/${tenant}${normalized}`;
}

/** Forbidden external hosts (design: never touch live production URLs). */
const BLOCKED_URL_SUBSTRINGS = ['nanosoft.africa'];

export function assertAllowedNavigationUrl(url: string): void {
  const lower = url.toLowerCase();
  for (const blocked of BLOCKED_URL_SUBSTRINGS) {
    if (lower.includes(blocked)) {
      throw new Error(`E2E must not navigate to blocked URL: ${blocked}`);
    }
  }
}

export function attachBlockedUrlGuard(page: import('@playwright/test').Page): void {
  page.on('framenavigated', (frame) => {
    if (frame === page.mainFrame()) {
      assertAllowedNavigationUrl(frame.url());
    }
  });
  page.on('request', (request) => {
    assertAllowedNavigationUrl(request.url());
  });
}