#!/usr/bin/env node
// Deterministic guardrail: fails if any typographic curly quote leaks into source TS.
// Curly quotes (U+2018/U+2019/U+201C/U+201D) have broken the Angular build before;
// they are visually indistinguishable from ASCII quotes and slip in via copy/paste.

import { readFile, readdir } from 'node:fs/promises';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { dirname } from 'node:path';

const FRONT_ROOT = dirname(dirname(fileURLToPath(import.meta.url)));
const SRC_ROOT = join(FRONT_ROOT, 'src');

const FORBIDDEN = new Map([
  ['‘', 'U+2018 LEFT SINGLE QUOTATION MARK'],
  ['’', 'U+2019 RIGHT SINGLE QUOTATION MARK'],
  ['“', 'U+201C LEFT DOUBLE QUOTATION MARK'],
  ['”', 'U+201D RIGHT DOUBLE QUOTATION MARK'],
]);

const FORBIDDEN_RE = new RegExp(`[${[...FORBIDDEN.keys()].join('')}]`, 'g');

async function collectTsFiles(dir) {
  const out = [];
  for (const entry of await readdir(dir, { withFileTypes: true })) {
    const full = join(dir, entry.name);
    if (entry.isDirectory()) {
      out.push(...(await collectTsFiles(full)));
    } else if (entry.isFile() && entry.name.endsWith('.ts')) {
      out.push(full);
    }
  }
  return out;
}

async function scanFile(path) {
  const offenders = [];
  const lines = (await readFile(path, 'utf8')).split(/\r?\n/);
  lines.forEach((line, idx) => {
    let match;
    FORBIDDEN_RE.lastIndex = 0;
    while ((match = FORBIDDEN_RE.exec(line)) !== null) {
      offenders.push({
        line: idx + 1,
        col: match.index + 1,
        label: FORBIDDEN.get(match[0]),
      });
    }
  });
  return offenders;
}

const files = await collectTsFiles(SRC_ROOT);
let total = 0;

for (const file of files) {
  const offenders = await scanFile(file);
  for (const { line, col, label } of offenders) {
    total += 1;
    console.error(`${relative(FRONT_ROOT, file)}:${line}:${col} forbidden ${label}`);
  }
}

if (total > 0) {
  console.error(`\nFound ${total} forbidden curly quote(s). Replace with straight quotes or backticks.`);
  process.exit(1);
}

console.log(`check-no-smart-quotes: OK (${files.length} TS files scanned, no curly quotes).`);
