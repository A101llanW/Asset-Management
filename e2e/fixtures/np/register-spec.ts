import { test } from '@playwright/test';
import { installNpMrSuiteGuard } from '../np-mr-guard';
import { guardPage, type NpTestDef } from '../np-mr-helpers';

const FIXME_IDS = new Set(['NP-052', 'NP-065', 'NP-066']);

export function registerNpTests(defs: NpTestDef[]): void {
  installNpMrSuiteGuard();
  for (const def of defs) {
    const title = `${def.id} ${def.title}`;
    const runBody = async ({
      page,
      context,
    }: {
      page: import('@playwright/test').Page;
      context?: import('@playwright/test').BrowserContext;
    }) => {
      guardPage(page);
      await def.run({ page, context });
    };
    if (FIXME_IDS.has(def.id)) {
      test.fixme(title, runBody);
    } else {
      test(title, runBody);
    }
  }
}