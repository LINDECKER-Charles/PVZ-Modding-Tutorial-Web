# PP2-F1 · Doublon de PDP sur la card de question (preview)

> Lot FIX-PREPROD-2 · Domaine : Forum · Type : front · Priorité : moyenne · Cause : introduit par [PP-S2](./PP-S2-pseudos-cliquables.md)

## Objectif

Corriger l'affichage de **deux fois la photo de profil** de l'auteur sur la card d'aperçu d'une question.

## Cause racine

Dans `components/forum/topic-card/topic-card.html`, l'auteur est rendu **deux fois** :
- un `<app-avatar>` autonome (~ligne 71),
- **puis** un `<app-author-link>` (~ligne 78) qui **contient déjà un `app-avatar`** (le composant author-link affiche avatar **+** pseudo, cf. `components/shared/author-link/author-link.ts`).

→ Deux avatars s'affichent. Régression introduite en ajoutant `app-author-link` (PP-S2) sans retirer l'avatar existant.

## Zones de code

- `front/src/app/components/forum/topic-card/topic-card.html`
- (référence) `front/src/app/components/shared/author-link/author-link.ts`

## Étapes d'implémentation (front)

1. **Supprimer le `<app-avatar>` autonome** (~ligne 71) et laisser `<app-author-link>` gérer avatar **+** pseudo (il expose `size`, `srcset`, `showName`, `stopPropagation`).
2. Régler la `size` de l'avatar via l'input de `app-author-link` pour conserver le rendu d'origine.
3. Conserver `stopPropagation` si la card est cliquable (éviter le déclenchement de la navigation parente).
4. Vérifier l'alignement (le `app-role-badge` reste à sa place) et le responsive.

## Critères d'acceptation

- Une seule PDP affichée par auteur sur la card de question.
- Avatar + pseudo cliquables vers le profil public (comportement PP-S2 conservé).
- Aucun décalage de mise en page ; rendu identique hors le doublon.
