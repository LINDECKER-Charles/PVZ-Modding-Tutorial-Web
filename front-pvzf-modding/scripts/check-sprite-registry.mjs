/**
 * Verification de coherence du registre de sprites PvZ
 * (src/app/components/shared/pvzf-sprite/pvzf-sprites.ts) avec les fichiers reels.
 *
 * POURQUOI UN SCRIPT NODE ET PAS UNE SPEC KARMA : la source de verite (derives
 * commites public/assets/pvzf/*) vit HORS de src/,
 * donc hors du perimetre tsconfig/bundler de la cible test ; un import JSON
 * relatif qui s'echappe de src/ est fragile sous Karma (resolution + watch).
 * On verifie donc sur disque, cote Node, en parsant le registre TS (regex sur un
 * format volontairement declaratif).
 *
 * Verifie pour chaque entree du registre :
 *   1. le PNG source `public/{base}.png` existe ;
 *   2. width/height declares == dimensions intrinseques lues dans l'en-tete PNG ;
 *   3. chaque largeur declaree a ses derives `{base}.{w}.webp` et `{base}.{w}.avif` ;
 *   4. les largeurs declarees correspondent EXACTEMENT aux variantes presentes sur
 *      disque (ni manquante ni fantome). Le manifest .cache/image-derivatives.json
 *      n'est qu'un cache local du generateur (ignore par git) : la verification ne
 *      doit pas en dependre, sinon elle echoue sur tout checkout propre (CI).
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

/** Largeurs des variantes `{base}.{w}.webp|avif` presentes sur disque pour une source. */
async function diskWidths(base) {
  const dir = path.join(PUBLIC_ROOT, path.dirname(base));
  const name = path.basename(base).replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const variant = new RegExp(`^${name}\\.(\\d+)\\.(?:webp|avif)$`);
  const widths = new Set();
  for (const file of await fs.readdir(dir)) {
    const m = file.match(variant);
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

    // 4 : exactitude vis-a-vis des variantes presentes (aucune variante fantome).
    const present = await diskWidths(entry.base);
    const declared = [...entry.widths].sort((a, b) => a - b);
    if (declared.join(',') !== present.join(',')) {
      errors.push(
        `${label} : widths declares [${declared}] != derives presents [${present}] (relancer npm run assets:images ou corriger le registre)`,
      );
    }
  }

  if (errors.length > 0) {
    console.error(`[sprites] ${errors.length} incoherence(s) registre <-> derives :`);
    for (const message of errors) console.error(`  - ${message}`);
    process.exitCode = 1;
    return;
  }
  console.log(`[sprites] OK : ${entries.length} sprites coherents avec les derives commites`);
}

main().catch((error) => {
  console.error(`[sprites] echec inattendu : ${error.message}`);
  process.exitCode = 1;
});
