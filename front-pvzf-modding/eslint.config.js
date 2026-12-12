// @ts-check
const eslint = require('@eslint/js');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

/**
 * ESLint 10 flat config for Angular 22.
 *
 * - TypeScript: eslint:recommended + typescript-eslint:recommended +
 *   angular-eslint:recommended. We rely on typescript-eslint `projectService`
 *   for the type-aware bits it needs without forcing a heavy type-checked
 *   ruleset that would produce noisy false positives.
 * - Templates: angular-eslint template:recommended + template:accessibility
 *   (a11y is a first-class requirement for this project).
 *
 * Run via the npm script `lint:eslint`, which lints the src TS and HTML globs.
 */
module.exports = tseslint.config(
  {
    ignores: [
      'dist/**',
      'coverage/**',
      'node_modules/**',
      '.angular/**',
      'playwright-report/**',
      'e2e/**',
      'out-tsc/**',
    ],
  },
  {
    files: ['**/*.ts'],
    languageOptions: {
      parserOptions: {
        // Lets typescript-eslint resolve the program
        // from tsconfig automatically, no explicit `project` array to maintain.
        projectService: true,
        tsconfigRootDir: __dirname,
      },
    },
    extends: [
      eslint.configs.recommended,
      ...tseslint.configs.recommended,
      ...angular.configs.tsRecommended,
    ],
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/directive-selector': [
        'error',
        { type: 'attribute', prefix: 'app', style: 'camelCase' },
      ],
      '@angular-eslint/component-selector': [
        'error',
        { type: 'element', prefix: 'app', style: 'kebab-case' },
      ],
    },
  },
  {
    files: ['**/*.html'],
    extends: [
      ...angular.configs.templateRecommended,
      ...angular.configs.templateAccessibility,
    ],
    rules: {
      // `x != null` est l'idiome volontaire "ni null ni undefined" : le convertir
      // en `!== null` changerait le comportement (undefined passerait), et le
      // doubler (`!== null && !== undefined`) alourdirait les templates.
      '@angular-eslint/template/eqeqeq': ['error', { allowNullOrUndefined: true }],
      // <app-select> porte un <button role="combobox"> labellisable : un <label>
      // qui l'enveloppe lui est associé comme à un contrôle natif.
      '@angular-eslint/template/label-has-associated-control': [
        'error',
        { controlComponents: ['app-select'] },
      ],
    },
  }
);
