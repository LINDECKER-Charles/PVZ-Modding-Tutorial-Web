#!/usr/bin/env node
/**
 * Scanners de la CI, lancés depuis leurs images Docker épinglées par digest : la CI et
 * test.ps1 exécutent exactement les mêmes binaires, sans rien installer sur le poste.
 *
 *   node scripts/ci/scan.mjs actionlint        workflows GitHub Actions (+ shellcheck intégré)
 *   node scripts/ci/scan.mjs secrets           gitleaks sur tout l'historique de HEAD (redacté)
 *   node scripts/ci/scan.mjs deps              trivy : lockfile npm et paquets NuGet restaurés
 *   node scripts/ci/scan.mjs images <ref...>   trivy : images construites + SBOM CycloneDX
 *
 * Exceptions de vulnérabilités : .trivyignore.yaml (motivées, datées, à échéance).
 * Code de sortie : celui du scanner (0 = propre).
 */
import { spawnSync } from 'node:child_process';
import { copyFileSync, mkdirSync, rmSync } from 'node:fs';
import { homedir, tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const OUT = join(ROOT, '.test-artifacts', 'security');

// Mettre à jour version ET digest ensemble (docker pull <image>:<version>, puis RepoDigests).
export const IMAGES = {
  actionlint: 'rhysd/actionlint:1.7.12@sha256:b1934ee5f1c509618f2508e6eb47ee0d3520686341fec936f3b79331f9315667',
  gitleaks: 'ghcr.io/gitleaks/gitleaks:v8.30.1@sha256:c00b6bd0aeb3071cbcb79009cb16a60dd9e0a7c60e2be9ab65d25e6bc8abbb7f',
  trivy: 'aquasec/trivy:0.77.0@sha256:6c905f47039ccead7e05e9c452b9a880e02d5a410d7eb6b70fa71fd9f7f54a36',
};

const TRIVY_CACHE = process.env.TRIVY_CACHE_DIR ?? join(homedir(), '.cache', 'trivy');
const SCAN_SKIP_DIRS = [
  '**/node_modules', '**/bin/Debug', '**/obj', '**/.angular', '**/.lighthouseci', '**/coverage',
  '**/graphify-out', '/repo/back-pvzf-modding.Tests/bin', '/repo/back-pvzf-modding.IntegrationTests/bin',
  '/repo/front-pvzf-modding/dist', '/repo/back-pvzf-modding/wwwroot', '/repo/.test-artifacts', '/repo/design',
];
const TRIVY_COMMON = ['--severity', 'HIGH,CRITICAL', '--ignore-unfixed', '--exit-code', '1', '--ignorefile', '/repo/.trivyignore.yaml', '--no-progress'];

function docker(args) {
  const res = spawnSync('docker', args, { stdio: 'inherit' });
  if (res.error) throw res.error;
  return res.status ?? 1;
}

function trivy(args, { socket = false } = {}) {
  mkdirSync(TRIVY_CACHE, { recursive: true });
  mkdirSync(OUT, { recursive: true });
  return docker([
    'run', '--rm',
    '-v', `${ROOT}:/repo`,
    '-v', `${TRIVY_CACHE}:/root/.cache/trivy`,
    ...(socket ? ['-v', '/var/run/docker.sock:/var/run/docker.sock'] : []),
    IMAGES.trivy, ...args,
  ]);
}

const commands = {
  actionlint: () => docker(['run', '--rm', '-v', `${ROOT}:/repo`, '-w', '/repo', IMAGES.actionlint, '-no-color', '-oneline']),

  // Historique entier de HEAD, sur un clone local jetable : un worktree a un .git-fichier qui
  // pointe hors du montage, un clone a un vrai .git. --redact : aucune valeur n'est affichée.
  // Faux positifs : exceptions ciblées (règle + chemin) dans .gitleaks.toml, chacune justifiée.
  secrets: () => {
    const clone = join(tmpdir(), `pvzf-gitleaks-${process.pid}`);
    rmSync(clone, { recursive: true, force: true });
    try {
      const head = spawnSync('git', ['-C', ROOT, 'rev-parse', 'HEAD'], { encoding: 'utf8' }).stdout.trim();
      if (spawnSync('git', ['clone', '--quiet', '--no-checkout', '--no-local', ROOT, clone], { stdio: 'inherit' }).status !== 0) return 1;
      spawnSync('git', ['-C', clone, 'checkout', '--quiet', '--detach', head], { stdio: 'inherit' });
      // Configuration de l'arbre de travail : une exception en cours de revue s'applique déjà.
      copyFileSync(join(ROOT, '.gitleaks.toml'), join(clone, '.gitleaks.toml'));
      return docker([
        'run', '--rm', '-v', `${clone}:/scan`, IMAGES.gitleaks,
        'git', '/scan', '--log-opts=HEAD', '--config', '/scan/.gitleaks.toml',
        '--redact', '--no-banner', '--no-color', '--exit-code', '1', '-v',
      ]);
    } finally {
      rmSync(clone, { recursive: true, force: true });
    }
  },

  // Lockfile npm (front) et *.deps.json des projets .NET : trivy ne lit pas les csproj, d'où
  // le build Release de la solution (application ET projets de tests) avant l'analyse.
  deps: () => {
    const build = spawnSync('dotnet', ['build', join(ROOT, 'Boiler-Auth-HTTP-Cookie.sln'), '-c', 'Release', '-nologo', '-v', 'q'], { stdio: 'inherit' });
    if (build.status !== 0) {
      console.error('scan deps : build .NET en échec, analyse impossible');
      return build.status ?? 1;
    }
    return trivy([
      'fs', '--scanners', 'vuln', ...TRIVY_COMMON,
      // Sources lues : package-lock.json et les *.deps.json du build Release ci-dessus. Le
      // reste (dépendances installées, builds Debug et de tests, caches) ne décrit rien de
      // livré et, sur un poste de dev, fait dépasser le délai de parcours.
      ...SCAN_SKIP_DIRS.flatMap(dir => ['--skip-dirs', dir]),
      '--timeout', '15m',
      '--format', 'table', '/repo',
    ]);
  },

  images: (refs) => {
    if (refs.length === 0) {
      console.error('scan images : aucune image donnée');
      return 2;
    }
    let status = 0;
    for (const ref of refs) {
      const name = ref.replace(/[^A-Za-z0-9_.-]+/g, '_');
      // SBOM d'abord (artefact, jamais bloquant), puis la porte de vulnérabilités.
      trivy(['image', '--format', 'cyclonedx', '--output', `/repo/.test-artifacts/security/sbom-${name}.cdx.json`, '--no-progress', ref], { socket: true });
      status = Math.max(status, trivy(['image', '--scanners', 'vuln', ...TRIVY_COMMON, ref], { socket: true }));
    }
    return status;
  },
};

const [command, ...rest] = process.argv.slice(2);
if (!commands[command]) {
  console.error(`Usage : scan.mjs ${Object.keys(commands).join('|')} [args]`);
  process.exit(2);
}
process.exit(await commands[command](rest));
