# 23 · Contrast checker — thèmes clair et sombre

> Phase 3 — Test · Dépend de : [11 Tests unitaires](./11-test-unitaires-coverage.md), [12 A11y/E2E](./12-test-accessibilite-e2e-lighthouse.md) · Débloque : —

## Objectif

Vérifier que les **contrastes de couleur** respectent les seuils WCAG (AA : 4.5:1 texte normal, 3:1 texte large et composants), **sur le thème clair ET le thème sombre**.

## État existant

- Tokens de thème déjà en place (commit `style(front/shared): ... styles markdown et tokens de thème`) → thèmes clair/sombre pilotés par variables.
- axe-core intégré en feature 12 (inclut des règles de contraste).

## Dépendances

- **Amont** : 12 (axe-core / Playwright) ; tokens de thème.
- **Aval** : aucune.

## Étapes principales

1. **Audit automatisé** : exécuter axe-core (règle `color-contrast`) sur les pages clés, **dans les deux thèmes** (basculer le thème avant l'audit dans Playwright).
2. **Audit des tokens** : script qui calcule le ratio de contraste de chaque paire texte/fond définie dans les tokens, pour clair et sombre, et liste les paires sous le seuil.
3. Couvrir les états : liens, boutons (normal/hover/disabled), placeholders, messages d'erreur, badges/notifications, callouts de tuto, code.
4. Corriger les tokens/usages non conformes (ajuster les couleurs, pas seulement masquer).

## Fichiers impactés

- `e2e/` (audit contraste dans les deux thèmes)
- Script d'audit des tokens (`front/`)
- `front/src/styles/` (tokens/thème à corriger)
- `devops-pvzf-modding/` (job CI)

## Points d'attention

- **Deux thèmes** : un ratio conforme en clair peut échouer en sombre (et inversement) → toujours tester les deux.
- **États interactifs** : hover/focus/disabled sont souvent les oubliés.
- **Texte sur image / overlay** : vérifier les cas de texte au-dessus d'images (vignettes, héros).
- **Daltonisme** : ne pas véhiculer une information par la seule couleur (recoupe l'a11y, feature 12).
- **Seuils** : AA minimum ; viser AAA (7:1) sur le corps de texte si possible.

## Critères d'acceptation

- Aucune violation de contraste axe-core sur les pages clés, en thème clair et sombre.
- Toutes les paires texte/fond des tokens passent le seuil AA dans les deux thèmes.
- Les états interactifs (hover/focus/disabled) sont conformes.
