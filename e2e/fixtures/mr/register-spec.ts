import { test } from '@playwright/test';
import { guardPage, type MrTestDef } from '../np-mr-helpers';

export function registerMrTests(defs: MrTestDef[]): void {
  for (const def of defs) {
    const title = `${def.id} ${def.title}`;
    test(title, async ({ page, context }, testInfo) => {
      guardPage(page);
      await def.run({ page, context, testInfo });
    });
  }
}