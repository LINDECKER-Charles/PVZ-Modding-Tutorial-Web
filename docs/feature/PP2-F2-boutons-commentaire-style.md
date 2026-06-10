# PP2-F2 · Boutons de commentaire « téléverser » et « annuler » sans style

> Lot FIX-PREPROD-2 · Domaine : Forum · Type : front · Priorité : basse · Recoupe : [32 Style global](./32-style-global-charte.md), [PP-T1](./PP-T1-tutorial-boutons-style.md)

## Objectif

Styler les boutons **téléverser** (insérer une image) et **annuler** du composer de commentaires, actuellement sans style.

## Symptôme / cause

Dans `components/forum/topic-detail/comment-thread/comment-thread.html`, les actions utilisent les classes `ghost-btn` / `compact-btn` (réponses ~lignes 90-95, composer racine ~lignes 144-146). Le composant d'upload `components/shared/image-upload/image-upload.html` utilise aussi `primary-btn compact-btn` (upload, ~ligne 72) et `ghost-btn compact-btn` (annuler, ~lignes 78-85). Ces classes ne sont **pas stylées dans le scope encapsulé** de ces composants → rendu brut.

## Zones de code

- `front/src/app/components/forum/topic-detail/comment-thread/comment-thread.html` + `.css`
- `front/src/app/components/shared/image-upload/image-upload.html` + `.css`
- Définitions de `ghost-btn` / `primary-btn` / `compact-btn` (global vs par composant)

## Étapes d'implémentation (front)

1. Localiser où sont définis `ghost-btn`, `primary-btn`, `compact-btn`. S'ils sont globaux, vérifier pourquoi ils ne s'appliquent pas ici (encapsulation `ViewEncapsulation`) ; sinon importer/rejouer la charte de bouton dans `comment-thread.css` et `image-upload.css`.
2. Harmoniser avec les boutons du reste du site : états **hover / focus-visible / disabled**, thèmes clair/sombre.
3. Vérifier les deux contextes : composer racine **et** formulaire de réponse imbriqué, plus le panneau d'upload d'image.
4. **Aucun émoji** ; libellés i18n conservés (`shared.imageUpload.insertButton`, `shared.imageUpload.upload`, `common.cancel`).

## Critères d'acceptation

- Les boutons « téléverser » et « annuler » (réponse, composer racine, panneau upload) sont stylés comme le reste du site.
- États hover/focus/disabled cohérents, clair et sombre.
- Aucun émoji ; libellés traduits.
