# 32 · Implémenter le nouveau style global (charte PvZ)

> Phase 1 — Feature (refonte design) · Dépend de : [24 Design-system](./24-design-system-composants-partages.md) · Lié à : [25→31](../diagramme-dependances.md) (application par page), [FIX-2](./FIX-backlog.md) (purge émojis)

## Objectif

Appliquer la **charte graphique PvZ** (dossier `design/`) **de façon globale et cohérente** à toute l'application, pour que tout soit « clean » dès maintenant (le PO fera un redesign plus tard mais ne veut pas avoir à repasser sur du travail bâclé).

## État existant (issu de l'audit)

**Bonne nouvelle : la charte est déjà largement implémentée.** `front/src/styles/tokens.css` reprend fidèlement les primitives de `design/styles/pvzf-core.css` (couleurs pelouse/fusion/bois/ciel, dégradés, typographies Luckiest Guy/Fredoka/Nunito/JetBrains/Caveat, rayons, ombres « sticker », espacements), avec une couche d'**alias sémantiques** (`--surface-*`, `--ink-*`, `--accent`, callouts). Le **thème clair/sombre** est fonctionnel (`services/core/theme.ts`, signals + persistance + `prefers-reduced-motion`) et va même au-delà de la charte.

Le travail restant est donc surtout de l'**harmonisation et de l'application**, pas une reconstruction.

## À faire

1. **Purge des émojis** → SVG/sprites partout (détaillé dans [FIX-2](./FIX-backlog.md)). C'est le principal écart fonctionnel avec la charte (« iconographie peinte cartoon », pas d'émoji).
2. **Aligner la nomenclature** des composants de base sur la charte si on veut coller au design (`pvzf-core.css`) :
   - boutons : le front a `.btn-primary/.btn-secondary/.btn-danger/.btn-leaf` ; la charte nomme `.btn-seed` (CTA doré « seed packet »), `.btn-leaf`, `.btn-wood`, `.btn-ghost`. Réconcilier (alias ou renommage).
   - inputs : la charte attend `.input-wood` ; le front a `.input-field` (rôle équivalent). Aligner.
3. **Appliquer les composants chartés par page** : c'est l'objet des fiches [25→31](./25-refonte-forum-liste.md) (forum, détail question, hub, module, éditeur, messagerie, notifications). Cette feature 32 garantit le **socle commun** (tokens, boutons, inputs, page-head/ph-sun, cards parchemin, callouts almanach, `fusion-sep`, `argor`/`progbar`, `state-box`).
4. **Vérifier la couverture thème sombre** sur tous les composants nouvellement habillés (recoupe [23 Contrast checker](./23-test-contraste-themes.md)).

## Fichiers impactés

- `front/src/styles/` (tokens, boutons, inputs — alignement nomenclature)
- Composants partagés ([24](./24-design-system-composants-partages.md))
- Transverse : tous les templates touchés par la purge émojis ([FIX-2](./FIX-backlog.md))

## Points d'attention

- **Ne pas reconstruire l'existant** : tokens + thème sont déjà là et de qualité. Se concentrer sur émojis + nomenclature + application par page.
- **Règle iconographie** : aucun émoji (ajoutée au `CLAUDE.md`).
- **Cohérence** : un seul jeu de boutons/inputs/cards, pas de markup ad hoc par page.
- **a11y / thèmes** : SVG en `currentColor`, contrastes validés clair **et** sombre.

## Critères d'acceptation

- Zéro émoji dans l'app (SVG/sprites uniquement).
- Boutons/inputs/cards suivent une nomenclature unique alignée sur la charte.
- Les pages 25→31 consomment le socle charté ; rendu cohérent en clair et sombre.
