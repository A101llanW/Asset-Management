import { test } from '@playwright/test';
import { installNpMrSuiteGuard } from '../np-mr-guard';
import { guardPage, type MrTestDef } from '../np-mr-helpers';

export function registerMrTests(defs: MrTestDef[]): void {
  installNpMrSuiteGuard();
  for (const def of defs) {
    const title = `${def.id} ${def.title}`;
    test(title, async ({ page, context }, testInfo) => {
      guardPage(page);
      await def.run({ page, context, testInfo });
    });
  }
}