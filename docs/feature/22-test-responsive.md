# 22 · Vérification responsive de l'application

> Phase 3 — Test · Dépend de : [11 Tests unitaires](./11-test-unitaires-coverage.md), [12 A11y/E2E](./12-test-accessibilite-e2e-lighthouse.md) · Débloque : —

## Objectif

Vérifier que l'application est **responsive** sur l'ensemble des points de rupture (mobile / tablette / desktop), sur tous les écrans clés, y compris ceux ajoutés par les nouvelles features.

## État existant

- Front Angular + SSR ; suite E2E Playwright mise en place en feature 12 (réutilisable pour le multi-viewport).
- Écrans à couvrir : forum, tuto (lecture + éditeur, dont la palette sticky de la feature 15), messagerie, notifications, admin, pages légales/contact.

## Dépendances

- **Amont** : 12 (infra Playwright). Idéalement après que tous les écrans existent.
- **Aval** : aucune.

## Étapes principales

1. Définir la matrice de viewports (ex. 360×640, 768×1024, 1280×800, 1920×1080) et les écrans clés.
2. **Tests automatisés** : Playwright multi-viewport + captures, détection d'overflow horizontal, éléments tronqués/superposés.
3. **Snapshots visuels** (optionnel) : comparaison de captures par viewport pour repérer les régressions.
4. **Revue manuelle** des points sensibles : éditeur de tuto (palette sticky feature 15), tableaux admin (poids wwwroot 19, logs 17), fil de messagerie, galeries d'images.
5. Corriger les cas cassés (grilles, débordements, cibles tactiles trop petites).

## Fichiers impactés

- `e2e/` (scénarios multi-viewport Playwright)
- Composants/SCSS front à corriger
- `devops-pvzf-modding/` (job CI)

## Points d'attention

- **Pas d'overflow horizontal** sur mobile (piège classique : tableaux, blocs code, images).
- **Cibles tactiles** ≥ 44px (recoupe l'a11y, feature 12).
- **Sticky/fixed** : la palette de la feature 15 et le header ne doivent pas masquer le contenu sur petit écran.
- **Orientation** : vérifier portrait/paysage sur mobile.
- **Cohérence avec l'a11y** : mutualiser avec la feature 12 (même harnais Playwright).

## Critères d'acceptation

- Aucun débordement horizontal ni élément tronqué sur les viewports cibles.
- Les écrans clés sont utilisables et lisibles du mobile au desktop.
- Les régressions responsive sont détectées en CI.
