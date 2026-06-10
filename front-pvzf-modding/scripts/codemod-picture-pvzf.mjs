/**
 * Codemod ponctuel : enveloppe les <img src="assets/pvzf/*.png"> statiques dans un
 * <picture> avec sources AVIF/WebP (variante 480, cf. generate-image-derivatives.mjs).
 * Conserve le tag <img> original a l'identique (alt/aria-hidden/classes/dimensions).
 * Exclusion : imgs deja sous <picture>.
 */
import { promises as fs } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const FRONT_ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const SRC = path.join(FRONT_ROOT, 'src');

const EXCLUDED_FILES = new Set();

async function listHtml(dir) {
  const out = [];
  for (const entry of await fs.readdir(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) out.push(...(await listHtml(full)));
    else if (entry.name.endsWith('.html') && !EXCLUDED_FILES.has(entry.name)) out.push(full);
  }
  return out;
}

const IMG_TAG = /<img\b[^>]*?>/gs;
const STATIC_SRC = /\bsrc="(\/?assets\/pvzf\/[\w-]+)\.png"/;

function insidePicture(content, index) {
  const before = content.slice(0, index);
  return before.lastIndexOf('<picture') > before.lastIndexOf('</picture>');
}

function indentOf(content, index) {
  const lineStart = content.lastIndexOf('\n', index - 1) + 1;
  const prefix = content.slice(lineStart, index);
  return /^\s*$/.test(prefix) ? prefix : null;
}

let totalFiles = 0;
let totalImgs = 0;

for (const file of await listHtml(SRC)) {
  const content = await fs.readFile(file, 'utf8');
  let result = '';
  let cursor = 0;
  let changed = 0;

  for (const match of content.matchAll(IMG_TAG)) {
    const tag = match[0];
    const srcMatch = tag.match(STATIC_SRC);
    if (!srcMatch || insidePicture(content, match.index)) continue;

    const base = srcMatch[1];
    const indent = indentOf(content, match.index);
    const pad = indent === null ? '' : indent;
    const inner = indent === null ? tag : tag.split('\n').join('\n  ');

    const replacement =
      `<picture>\n` +
      `${pad}  <source srcset="${base}.480.avif" type="image/avif" />\n` +
      `${pad}  <source srcset="${base}.480.webp" type="image/webp" />\n` +
      `${pad}  ${inner}\n` +
      `${pad}</picture>`;

    result += content.slice(cursor, match.index) + replacement;
    cursor = match.index + tag.length;
    changed += 1;
  }

  if (changed > 0) {
    result += content.slice(cursor);
    await fs.writeFile(file, result, 'utf8');
    totalFiles += 1;
    totalImgs += changed;
    console.log(`[codemod] ${path.relative(FRONT_ROOT, file)} : ${changed} img(s)`);
  }
}

console.log(`[codemod] termine : ${totalImgs} img(s) dans ${totalFiles} fichier(s)`);
