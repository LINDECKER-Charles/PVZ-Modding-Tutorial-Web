#!/usr/bin/env node
/**
 * check-i18n.mjs — Audit des catalogues i18n (public/assets/i18n/*.json).
 *
 * Vérifie, en prenant en.json comme référence :
 *   1. Complétude   : chaque clé de en.json existe dans chaque langue.
 *   2. Orphelines   : aucune clé présente dans une langue mais absente de en.json.
 *   3. Valeurs vides: aucune valeur chaîne vide ("") si en.json est non vide.
 *   4. Émojis       : aucun émoji dans aucune valeur (règle stricte du projet,
 *                     cf. CLAUDE.md). Les glyphes géométriques monochromes
 *                     (▲ ▾ ✕ ← → …) sont tolérés.
 *   5. JSON valide  : chaque catalogue doit parser.
 *   6. Catalogues   : exactement les langues de SupportedLanguages.cs (back),
 *                     ni manquante ni surnuméraire (miroir back/front).
 *   7. Paramètres   : chaque valeur porte les mêmes {{param}} que en.json
 *                     (un paramètre traduit ou perdu s'affiche brut).
 *
 * Usage :
 *   node scripts/check-i18n.mjs            # audit complet, exit 1 si violation
 *   node scripts/check-i18n.mjs --verbose  # liste aussi les valeurs identiques
 *                                          # à l'anglais (informatif, non bloquant)
 *
 * Pensé pour la CI : exit code 0 = vert, 1 = violations.
 */
import { readFileSync, readdirSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const SCRIPT_DIR = dirname(fileURLToPath(import.meta.url));
const I18N_DIR = join(SCRIPT_DIR, '..', 'public', 'assets', 'i18n');
const BACK_LANGUAGES = join(SCRIPT_DIR, '..', '..', 'back-pvzf-modding', 'Infrastructure', 'Services', 'Application', 'I18n', 'SupportedLanguages.cs');
const PLACEHOLDER_RE = /{{\s*([\w.]+)\s*}}/g;
const REFERENCE = 'en.json';
const VERBOSE = process.argv.includes('--verbose');

// Émojis : pictogrammes, symboles colorés, variation selector emoji, etc.
// Les glyphes géométriques monochromes usuels sont volontairement hors du
// filet : formes U+25A0–U+25FF, flèches U+2190–U+21FF, ✓ U+2713 et ✕ U+2715
// (présentation texte, suivent currentColor — tolérés par CLAUDE.md).
const EMOJI_RE = /[\u{1F000}-\u{1FAFF}\u{1F900}-\u{1F9FF}\u{2600}-\u{26FF}\u{2700}-\u{2712}\u{2714}\u{2716}-\u{27BF}\u{FE0F}\u{2B00}-\u{2BFF}\u{1F1E6}-\u{1F1FF}]/u;

function flatten(obj, prefix = '', out = new Map()) {
  for (const [k, v] of Object.entries(obj)) {
    const key = prefix ? `${prefix}.${k}` : k;
    if (v !== null && typeof v === 'object' && !Array.isArray(v)) flatten(v, key, out);
    else out.set(key, v);
  }
  return out;
}

let violations = 0;
const fail = (msg) => { violations++; console.error(`  [FAIL] ${msg}`); };

const files = readdirSync(I18N_DIR).filter((f) => f.endsWith('.json'));
if (!files.includes(REFERENCE)) {
  console.error(`Référence ${REFERENCE} introuvable dans ${I18N_DIR}`);
  process.exit(1);
}

const catalogs = new Map();
for (const file of files) {
  try {
    catalogs.set(file, flatten(JSON.parse(readFileSync(join(I18N_DIR, file), 'utf8'))));
  } catch (e) {
    fail(`${file} : JSON invalide — ${e.message}`);
  }
}

const ref = catalogs.get(REFERENCE);
if (!ref) process.exit(1);

// Langues déclarées côté back : source de vérité du miroir back/front.
const declared = [...readFileSync(BACK_LANGUAGES, 'utf8').matchAll(/\["([A-Za-z-]+)"\]\s*=\s*\(/g)].map((m) => `${m[1]}.json`);
if (declared.length === 0) fail(`aucune langue lue dans ${BACK_LANGUAGES}`);
for (const f of declared.filter((f) => !files.includes(f))) fail(`catalogue manquant : ${f} (déclaré par SupportedLanguages.cs)`);
for (const f of files.filter((f) => !declared.includes(f))) fail(`catalogue surnuméraire : ${f} (absent de SupportedLanguages.cs)`);

const placeholders = (v) => [...new Set([...v.matchAll(PLACEHOLDER_RE)].map((m) => m[1]))].sort().join(',');

for (const [file, cat] of catalogs) {
  console.log(`\n=== ${file} (${cat.size} clés) ===`);
  let fileOk = true;

  if (file !== REFERENCE) {
    const missing = [...ref.keys()].filter((k) => !cat.has(k));
    const orphans = [...cat.keys()].filter((k) => !ref.has(k));
    for (const k of missing) { fail(`clé manquante : ${k}`); fileOk = false; }
    for (const k of orphans) { fail(`clé orpheline (absente de en.json) : ${k}`); fileOk = false; }
  }

  for (const [k, v] of cat) {
    if (typeof v !== 'string') continue;
    if (v === '' && typeof ref.get(k) === 'string' && ref.get(k) !== '') {
      fail(`valeur vide : ${k}`); fileOk = false;
    }
    const refValue = ref.get(k);
    if (file !== REFERENCE && typeof refValue === 'string' && placeholders(v) !== placeholders(refValue)) {
      fail(`paramètres divergents dans ${k} : {${placeholders(v)}} au lieu de {${placeholders(refValue)}}`);
      fileOk = false;
    }
    const emoji = v.match(EMOJI_RE);
    if (emoji) {
      fail(`émoji "${emoji[0]}" (U+${emoji[0].codePointAt(0).toString(16).toUpperCase()}) dans ${k} : ${JSON.stringify(v)}`);
      fileOk = false;
    }
  }

  if (VERBOSE && file !== REFERENCE) {
    const same = [...cat].filter(([k, v]) => typeof v === 'string' && v.length > 3 && /[a-z]{3}/i.test(v) && ref.get(k) === v);
    if (same.length) {
      console.log(`  [info] ${same.length} valeur(s) identiques à l'anglais (à vérifier manuellement) :`);
      for (const [k, v] of same) console.log(`    ${k} = ${JSON.stringify(v)}`);
    }
  }

  if (fileOk) console.log('  OK');
}

console.log(violations === 0 ? '\ncheck-i18n : OK (0 violation)' : `\ncheck-i18n : ${violations} violation(s)`);
process.exit(violations === 0 ? 0 : 1);
