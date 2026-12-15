/**
 * Generation des derives optimises (WebP + AVIF, plus variantes de largeur) pour les
 * assets raster statiques du repo.
 *
 * MODE MANUEL (volontaire) : ce script N'EST PLUS branche sur prebuild/prestart. Les
 * derives sont generes a la main puis COMMITES dans le repo (public/assets/**), si bien
 * qu'aucun calcul d'image n'a lieu au build ni au runtime serveur : l'app sert des
 * fichiers statiques deja prets. A relancer uniquement quand on ajoute/modifie un asset
 * raster source :  `npm run assets:images`  (ou `node scripts/generate-image-derivatives.mjs [--force]`).
 * Penser ensuite a committer les nouveaux .webp/.avif ainsi que le manifest .cache/image-derivatives.json.
 *
 * Politique (alignee sur la feature 02 / ImageProcessingService cote .NET) :
 *   - WebP qualite 80 (meme valeur que `WebpQuality` back) ; AVIF qualite 50,
 *     effort 7, chroma 4:2:0 (sprites cartoon : contours portes par la luma,
 *     -45 % mesure vs q60/effort 4 sans degradation visible, calibre Lighthouse
 *     "Improve image delivery" juin 2026).
 *   - Nommage `{nom}.{w}.{ext}` pour les variantes de largeur, `{nom}.{ext}` pour la
 *     pleine taille (meme convention que `VariantName`/`FullSizeName` back).
 *   - Jamais d'upscale : une variante n'est produite que si la source est assez large.
 *     Exception : la variante 480 est toujours emise (bornee a la largeur source) pour
 *     offrir une URL stable `.480.webp/.avif` aux composants a sprite dynamique.
 *   - Les sources (png/jpg/jpeg) ne sont JAMAIS modifiees ni supprimees ; les SVG et
 *     les icones PWA hors `assets/` sont hors perimetre.
 *
 * Idempotence : un manifest (hash sha256 de la source + liste des sorties) evite toute
 * regeneration inutile ; les derives orphelins (source supprimee) sont purges.
 */
import { createHash } from 'node:crypto';
import { promises as fs } from 'node:fs';
import path from 'node:path';
import process from 'node:process';
import { fileURLToPath } from 'node:url';
import sharp from 'sharp';

const FRONT_ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const REPO_ROOT = path.resolve(FRONT_ROOT, '..');

/** Racines a traiter (recursif). Les chemins absents sont ignores silencieusement. */
const ASSET_ROOTS = [
  path.join(FRONT_ROOT, 'public', 'assets'),
  // Assets publics statiques cote back (hors uploads utilisateurs, exclus plus bas).
  path.join(REPO_ROOT, 'back-pvzf-modding', 'wwwroot', 'public'),
];

const MANIFEST_PATH = path.join(FRONT_ROOT, '.cache', 'image-derivatives.json');

const RASTER_EXTENSIONS = new Set(['.png', '.jpg', '.jpeg']);
/**
 * Tout chemin contenant un de ces segments est exclu : contenus utilisateurs, logs, et
 * `email/` (images des e-mails, servies en PNG seul : les clients de messagerie ignorent
 * <picture>, WebP et AVIF).
 */
const EXCLUDED_SEGMENTS = new Set(['uploads', 'logs-app', 'node_modules', 'email']);

// Qualites alignees sur la feature 02 (WebP 80 cote back) ; reglages AVIF mesures
// sur les sprites du repo (voir en-tete).
const WEBP_QUALITY = 80;
const AVIF_OPTIONS = { quality: 50, effort: 7, chromaSubsampling: '4:2:0' };

/**
 * Largeurs cibles. 480 est toujours produit (borne a la largeur source, jamais d'upscale)
 * pour garantir une URL stable aux usages "sprite affiche dynamiquement". 96/192 couvrent
 * les sprites UI affiches petits (logo nav 32 px, icones 18-92 px) jusqu'en dpr 2-3 ;
 * 288 les mascottes decoratives 120-128 px en dpr 2 ; 384/576/640/768 couvrent la
 * mascotte hero (380 px CSS desktop, 240 px mobile) en dpr 1 / 1.5 / 2.625 / 2-3 sans
 * sur-livraison (paliers casses = Lighthouse "responsive images"). Pas de tier 960+,
 * aucun usage ne l'exige.
 */
const ALWAYS_WIDTH = 480;
const CONDITIONAL_WIDTHS = [96, 192, 288, 384, 576, 640, 768];

const force = process.argv.includes('--force');

/** Liste recursive des fichiers raster d'une racine, chemins absolus. */
async function listRasterFiles(root) {
  let entries;
  try {
    entries = await fs.readdir(root, { withFileTypes: true });
  } catch {
    return []; // racine absente : ignoree
  }
  const files = [];
  for (const entry of entries) {
    if (EXCLUDED_SEGMENTS.has(entry.name.toLowerCase())) continue;
    const full = path.join(root, entry.name);
    if (entry.isDirectory()) {
      files.push(...(await listRasterFiles(full)));
    } else if (RASTER_EXTENSIONS.has(path.extname(entry.name).toLowerCase())) {
      files.push(full);
    }
  }
  return files;
}

function sha256(buffer) {
  return createHash('sha256').update(buffer).digest('hex');
}

/** Cle de manifest stable et portable (relative au repo, separateurs POSIX). */
function manifestKey(absPath) {
  return path.relative(REPO_ROOT, absPath).split(path.sep).join('/');
}

async function readManifest() {
  try {
    return JSON.parse(await fs.readFile(MANIFEST_PATH, 'utf8'));
  } catch {
    return {};
  }
}

async function writeManifest(manifest) {
  await fs.mkdir(path.dirname(MANIFEST_PATH), { recursive: true });
  await fs.writeFile(MANIFEST_PATH, JSON.stringify(manifest, null, 2) + '\n', 'utf8');
}

/** Noms de sortie pour une source donnee : pleine taille + variantes de largeur. */
function plannedOutputs(sourcePath, sourceWidth) {
  const dir = path.dirname(sourcePath);
  const base = path.basename(sourcePath, path.extname(sourcePath));
  const outputs = [];
  for (const ext of ['webp', 'avif']) {
    outputs.push({ path: path.join(dir, `${base}.${ext}`), width: null, ext });
    outputs.push({ path: path.join(dir, `${base}.${ALWAYS_WIDTH}.${ext}`), width: ALWAYS_WIDTH, ext });
    for (const width of CONDITIONAL_WIDTHS) {
      if (sourceWidth >= width) {
        outputs.push({ path: path.join(dir, `${base}.${width}.${ext}`), width, ext });
      }
    }
  }
  return outputs;
}

async function encode(sourcePath, output) {
  let pipeline = sharp(sourcePath);
  if (output.width !== null) {
    pipeline = pipeline.resize({ width: output.width, withoutEnlargement: true });
  }
  pipeline =
    output.ext === 'webp'
      ? pipeline.webp({ quality: WEBP_QUALITY })
      : pipeline.avif(AVIF_OPTIONS);
  await pipeline.toFile(output.path);
}

async function fileExists(p) {
  try {
    await fs.access(p);
    return true;
  } catch {
    return false;
  }
}

async function main() {
  const started = Date.now();
  const sources = (await Promise.all(ASSET_ROOTS.map(listRasterFiles))).flat();
  const manifest = await readManifest();
  const nextManifest = {};

  let generated = 0;
  let skipped = 0;
  let sourceBytes = 0;
  let derivativeBytes = 0;
  const errors = [];

  for (const sourcePath of sources) {
    const key = manifestKey(sourcePath);
    try {
      const content = await fs.readFile(sourcePath);
      sourceBytes += content.length;
      const hash = sha256(content);
      const { width } = await sharp(content).metadata();
      const outputs = plannedOutputs(sourcePath, width ?? 0);

      const previous = manifest[key];
      const outputsExist = (
        await Promise.all(outputs.map((o) => fileExists(o.path)))
      ).every(Boolean);
      const upToDate = !force && previous?.hash === hash && outputsExist;

      if (upToDate) {
        skipped += 1;
      } else {
        for (const output of outputs) {
          await encode(sourcePath, output);
        }
        generated += 1;
        console.log(`[images] genere : ${key} (${outputs.length} derives)`);
      }

      for (const output of outputs) {
        derivativeBytes += (await fs.stat(output.path)).size;
      }
      nextManifest[key] = { hash, outputs: outputs.map((o) => manifestKey(o.path)) };
    } catch (error) {
      errors.push(`${key} : ${error.message}`);
    }
  }

  // Purge des derives orphelins : entrees de manifest dont la source a disparu.
  let pruned = 0;
  for (const [key, entry] of Object.entries(manifest)) {
    if (nextManifest[key] || !Array.isArray(entry?.outputs)) continue;
    for (const outputKey of entry.outputs) {
      const outputPath = path.join(REPO_ROOT, outputKey);
      if (await fileExists(outputPath)) {
        await fs.unlink(outputPath);
        pruned += 1;
      }
    }
  }

  await writeManifest(nextManifest);

  const mb = (n) => (n / (1024 * 1024)).toFixed(2);
  console.log(
    `[images] termine en ${((Date.now() - started) / 1000).toFixed(1)}s : ` +
      `${sources.length} sources (${mb(sourceBytes)} Mo), ${generated} generees, ` +
      `${skipped} a jour, ${pruned} derives purges, derives totaux ${mb(derivativeBytes)} Mo`,
  );

  if (errors.length > 0) {
    console.error(`[images] ${errors.length} erreur(s) :`);
    for (const message of errors) console.error(`  - ${message}`);
    process.exitCode = 1;
  }
}

main().catch((error) => {
  console.error(`[images] echec inattendu : ${error.message}`);
  process.exitCode = 1;
});
