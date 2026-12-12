#!/usr/bin/env node
/**
 * Dernière migration EF présente sur une référence git (défaut : origin/main, la release en
 * production). Sert de base à la montée de version testée par MigrationTests
 * (variable PVZF_IT_BASELINE_MIGRATION) : la CI et test.ps1 l'obtiennent par ce même script.
 *
 *   node scripts/ci/baseline-migration.mjs [ref]
 *
 * Sortie : l'identifiant de migration (ex. 20260610144429_DropModuleLessonTranslationGroups),
 * ou rien si la référence est introuvable (le test retombe alors sur l'avant-dernière migration).
 */
import { spawnSync } from 'node:child_process';

const MIGRATIONS_DIR = 'back-pvzf-modding/Migrations/';
const ref = process.argv[2] ?? 'origin/main';

const ls = spawnSync('git', ['ls-tree', '--name-only', `${ref}:${MIGRATIONS_DIR}`], { encoding: 'utf8' });
if (ls.status !== 0) {
  console.error(`baseline-migration : ${ref} introuvable, aucune baseline (${ls.stderr.trim()})`);
  process.exit(0);
}

const migrations = ls.stdout
  .split(/\r?\n/)
  .filter((f) => /^\d{14}_\w+\.cs$/.test(f) && !f.endsWith('.Designer.cs'))
  .map((f) => f.slice(0, -'.cs'.length))
  .sort();

if (migrations.length > 0) process.stdout.write(migrations.at(-1));
