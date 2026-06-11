/**
 * Verification de coherence du registre de sprites PvZ
 * (src/app/components/shared/pvzf-sprite/pvzf-sprites.ts) avec les fichiers reels.
 *
 * POURQUOI UN SCRIPT NODE ET PAS UNE SPEC KARMA : la source de verite (manifest
 * .cache/image-derivatives.json + derives public/assets/pvzf/*) vit HORS de src/,
 * donc hors du perimetre tsconfig/bundler de la cible test ; un import JSON
 * relatif qui s'echappe de src/ est fragile sous Karma (resolution + watch).
 * On verifie donc sur disque, cote Node, en parsant le registre TS (regex sur un
 * format volontairement declaratif).
 *
 * Verifie pour chaque entree du registre :
 *   1. le PNG source `public/{base}.png` existe ;
 *   2. width/height declares == dimensions intrinseques lues dans l'en-tete PNG ;
 *   3. chaque largeur declaree a ses derives `{base}.{w}.webp` et `{base}.{w}.avif` ;
 *   4. les largeurs declarees correspondent EXACTEMENT aux variantes du manifest
 *      (ni manquante ni fantome).
 *
 * Usage : `npm run check:sprites` (exit != 0 en cas d'incoherence).
 */
import { promises as fs } from 'node:fs';
import path from 'node:path';
import process from 'node:process';
import { fileURLToPath } from 'node:url';

const FRONT_ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const REGISTRY_PATH = path.join(
  FRONT_ROOT,
  'src/app/components/shared/pvzf-sprite/pvzf-sprites.ts',
);
const MANIFEST_PATH = path.join(FRONT_ROOT, '.cache', 'image-derivatives.json');
const PUBLIC_ROOT = path.join(FRONT_ROOT, 'public');

/** Parse le registre TS : constantes de paliers puis entrees `{ base, widths, width, height }`. */
function parseRegistry(source) {
  const aliases = {};
  for (const m of source.matchAll(/const\s+(\w+)\s*=\s*\[([\d\s,]+)\]\s*as\s+const/g)) {
    aliases[m[1]] = m[2].split(',').map((s) => Number(s.trim())).filter(Number.isFinite);
  }
  const entries = [];
  const entryRe =
    /base:\s*'([^']+)'\s*,\s*widths:\s*(\w+|\[[\d\s,]+\])\s*,\s*width:\s*(\d+)\s*,\s*height:\s*(\d+)/g;
  for (const m of source.matchAll(entryRe)) {
    const widths = m[2].startsWith('[')
      ? m[2].slice(1, -1).split(',').map((s) => Number(s.trim())).filter(Number.isFinite)
      : aliases[m[2]];
    entries.push({ base: m[1], widths, width: Number(m[3]), height: Number(m[4]) });
  }
  return entries;
}

function pngDimensions(buffer) {
  // En-tete PNG : IHDR a offset fixe (width @16, height @20, big-endian).
  return { width: buffer.readUInt32BE(16), height: buffer.readUInt32BE(20) };
}

async function fileExists(p) {
  try {
    await fs.access(p);
    return true;
  } catch {
    return false;
  }
}

/** Largeurs de variantes presentes dans le manifest pour une source donnee. */
function manifestWidths(manifest, base) {
  const key = `front-pvzf-modding/public/${base}.png`;
  const entry = manifest[key];
  if (!entry) return null;
  const widths = new Set();
  for (const output of entry.outputs) {
    const m = output.match(/\.(\d+)\.(?:webp|avif)$/);
    if (m) widths.add(Number(m[1]));
  }
  return [...widths].sort((a, b) => a - b);
}

async function main() {
  const errors = [];
  const registrySource = await fs.readFile(REGISTRY_PATH, 'utf8');
  const entries = parseRegistry(registrySource);
  if (entries.length === 0) {
    errors.push('aucune entree parsee dans le registre (format inattendu ?)');
  }
  const manifest = JSON.parse(await fs.readFile(MANIFEST_PATH, 'utf8'));

  for (const entry of entries) {
    const label = entry.base;
    if (!Array.isArray(entry.widths) || entry.widths.length === 0) {
      errors.push(`${label} : widths non resolus`);
      continue;
    }

    // 1+2 : PNG source et dimensions intrinseques.
    const pngPath = path.join(PUBLIC_ROOT, `${entry.base}.png`);
    if (!(await fileExists(pngPath))) {
      errors.push(`${label} : PNG source manquant (${pngPath})`);
    } else {
      const { width, height } = pngDimensions(await fs.readFile(pngPath));
      if (width !== entry.width || height !== entry.height) {
        errors.push(
          `${label} : dimensions declarees ${entry.width}x${entry.height} != intrinseques ${width}x${height}`,
        );
      }
    }

    // 3 : derives webp/avif pour chaque largeur declaree.
    for (const w of entry.widths) {
      for (const ext of ['webp', 'avif']) {
        const derivative = path.join(PUBLIC_ROOT, `${entry.base}.${w}.${ext}`);
        if (!(await fileExists(derivative))) {
          errors.push(`${label} : derive manquant ${entry.base}.${w}.${ext}`);
        }
      }
    }

    // 4 : exactitude vis-a-vis du manifest (source de verite du generateur).
    const expected = manifestWidths(manifest, entry.base);
    if (expected === null) {
      errors.push(`${label} : absent du manifest ${path.relative(FRONT_ROOT, MANIFEST_PATH)}`);
    } else {
      const declared = [...entry.widths].sort((a, b) => a - b);
      if (declared.join(',') !== expected.join(',')) {
        errors.push(
          `${label} : widths declares [${declared}] != manifest [${expected}] (relancer npm run assets:images ou corriger le registre)`,
        );
      }
    }
  }

  if (errors.length > 0) {
    console.error(`[sprites] ${errors.length} incoherence(s) registre <-> derives :`);
    for (const message of errors) console.error(`  - ${message}`);
    process.exitCode = 1;
    return;
  }
  console.log(`[sprites] OK : ${entries.length} sprites coherents avec les derives et le manifest`);
}

main().catch((error) => {
  console.error(`[sprites] echec inattendu : ${error.message}`);
  process.exitCode = 1;
});
