#!/usr/bin/env node
import { writeFileSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readFileSync } from 'node:fs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', 'fixtures');
const metaPath = join(dirname(fileURLToPath(import.meta.url)), 'gen-np-mr-registries.mjs');
const src = readFileSync(metaPath, 'utf8');
const npMeta = [...src.matchAll(/\['(NP-\d+)', '([^']+)', 'np\d+'\]/g)].map((m) => [m[1], m[2]]);
const mrMeta = [...src.matchAll(/\['(MR-\d+)', '([^']+)', 'mr\d+'\]/g)].map((m) => [m[1], m[2]]);

function build(kind, meta) {
  const h = kind === 'np' ? 'handlers' : 'handlers';
  const type = kind === 'np' ? 'NpTestDef' : 'MrTestDef';
  const array = kind === 'np' ? 'npTests' : 'mrTests';
  const lines = meta.map(([id, title]) => {
    const fn = kind + id.split('-')[1];
    return `  { id: '${id}', title: ${JSON.stringify(title)}, run: H.${fn} },`;
  });
  return `import type { ${type} } from '../np-mr-helpers';
import * as H from './${h}';

export const ${array}: ${type}[] = [
${lines.join('\n')}
];
`;
}

writeFileSync(join(root, 'np', 'registry.ts'), build('np', npMeta));
writeFileSync(join(root, 'mr', 'registry.ts'), build('mr', mrMeta));
console.log('registry.ts files written', npMeta.length, mrMeta.length);