import { registerNpTests } from '../fixtures/np/register-spec';
import { npTests } from '../fixtures/np/registry';

registerNpTests(
  npTests.filter((t) => {
    const n = Number.parseInt(t.id.replace('NP-', ''), 10);
    return n >= 62 && n <= 75;
  }),
);