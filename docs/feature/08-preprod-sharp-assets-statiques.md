# 08 · Sharp sur tous les assets statiques

> Phase 2 — Pré-prod · Dépend de : [02 Sharp/SEO](./02-sharp-formats-alternatifs-seo.md) · Débloque : [09 SEO](./09-preprod-seo.md)

## Objectif

Générer des **formats alternatifs optimisés** (WebP/AVIF + redimensionnements) pour **tous les assets statiques** du projet (logos, illustrations, placeholders, images du contenu éditorial), pas seulement les uploads utilisateurs.

## État existant

- Pipeline d'images (SixLabors.ImageSharp) introduit en feature 02, côté upload.
- Assets statiques dans `back/wwwroot/public/` et `front/src/assets/` (placeholders, etc.).

## Dépendances

- **Amont** : feature 02 (le service de conversion existe et est éprouvé).
- **Aval** : feature 09 (SEO) bénéficie des assets allégés (Lighthouse).

## Étapes principales

1. Choisir l'approche :
   - **Build-time front** : plugin/loader Angular ou script de build qui génère AVIF/WebP + tailles pour `src/assets`.
   - **Script outillé** : un script (Node `sharp` ou réutilisation du service .NET) parcourt les dossiers d'assets et génère les dérivés, commités ou produits au build.
2. Inventorier les assets concernés et leurs usages (`<img>`/CSS `background`).
3. Générer les dérivés et mettre à jour les références en `<picture>`/`image-set()`.
4. Intégrer au pipeline CI (`devops-pvzf-modding`) pour que tout nouvel asset soit traité.

## Fichiers impactés

- `front/src/assets/` + composants/CSS qui les référencent
- `back/wwwroot/public/`
- Scripts de build / configuration Angular
- `devops-pvzf-modding/` (étape CI)

## Points d'attention

- **Cohérence** : réutiliser la même config qualité/format que la feature 02.
- **Cache busting** : noms de fichiers versionnés pour le cache navigateur/CDN.
- **Ne pas regénérer inutilement** au build (cache d'assets).
- **SVG** : laisser les SVG tels quels (déjà optimaux) — cibler raster uniquement.

## Critères d'acceptation

- Les assets statiques raster sont servis en AVIF/WebP avec fallback.
- Lighthouse ne signale plus d'assets statiques non optimisés.
- Un nouvel asset ajouté passe automatiquement par le pipeline.
