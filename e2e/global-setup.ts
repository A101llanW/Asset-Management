import { execSync } from 'child_process';
import path from 'path';

function isLocalE2eTarget(): boolean {
  const fromEnv = (process.env.E2E_BASE_URL ?? '').trim();
  let host = 'localhost';
  if (fromEnv) {
    try {
      host = new URL(fromEnv.endsWith('/') ? fromEnv : `${fromEnv}/`).hostname.toLowerCase();
    } catch {
      return false;
    }
  }
  return host === 'localhost' || host === '127.0.0.1' || host === '::1';
}

export default async function globalSetup(): Promise<void> {
  if ((process.env.E2E_SKIP_GLOBAL_SETUP ?? '').trim() === '1') {
    return;
  }

  if (!isLocalE2eTarget()) {
    throw new Error(
      'Refusing Reset-E2eDatabase.ps1: E2E_BASE_URL is not localhost. Set E2E_SKIP_GLOBAL_SETUP=1 for remote targets.',
    );
  }

  const repoRoot = path.join(__dirname, '..');
  const script = path.join(repoRoot, 'tools', 'database', 'Reset-E2eDatabase.ps1');
  execSync(
    `powershell -NoProfile -ExecutionPolicy Bypass -File "${script}" -ConfirmDestructive`,
    {
      stdio: 'inherit',
      cwd: repoRoot,
    },
  );
}
