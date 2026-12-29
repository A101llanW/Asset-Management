import { registerMrTests } from '../fixtures/mr/register-spec';
import { mrTests } from '../fixtures/mr/registry';

registerMrTests(
  mrTests.filter((t) => {
    const n = Number.parseInt(t.id.replace('MR-', ''), 10);
    return n >= 57 && n <= 68;
  }),
);