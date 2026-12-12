# PP-T4 · Tutoriel — bibliothèque de blocs sticky en édition

> Lot FIX-PREPROD · Domaine : Tutoriel · Type : front · Priorité : moyenne · Dépend de : — · Recoupe : [15 Palette de blocs sticky](./15-editeur-menu-blocs-sticky.md) (marquée faite), [29 Éditeur de leçon](./29-refonte-editeur-lecon.md)

## Objectif

Rendre la **bibliothèque de blocs sticky** dans l'éditeur de mini-cours, pour qu'elle suive le scroll sur les longs tutoriels.

## Symptôme / cause

La [feature 15](./15-editeur-menu-blocs-sticky.md) couvrait déjà ce besoin et est cochée, mais en pratique la palette ne reste pas visible au scroll → **régression ou complétion**. À re-vérifier et corriger ici.

## Zones de code

- `front/src/app/components/tutorial/lesson-editor/` (layout éditeur + palette)
- `front/src/app/components/tutorial/block-library/` (si la palette y est factorisée)

## Étapes d'implémentation (front)

1. Reproduire : ouvrir un mini-cours long en édition, scroller, constater si la palette suit.
2. Layout : passer la colonne palette en `position: sticky; top: <offset>` avec un conteneur parent autorisant le sticky (pas d'`overflow` bloquant sur un ancêtre, hauteur correcte).
3. Gérer le cas **palette plus haute que le viewport** (scroll interne de la palette si nécessaire).
4. **Responsive** (cf. [PP-R1](./PP-R1-navbar-responsive.md)) : en petit écran, repli en panneau déroulant/accordéon plutôt que sticky latéral.
5. **a11y** : la palette reste atteignable au clavier ; focus non piégé.

## Points d'attention

- Vérifier qu'un ancêtre avec `overflow: hidden/auto` ne neutralise pas le `sticky`.
- Coordonner l'offset avec une éventuelle barre de nav sticky (cf. PP-R1).
- Confirmer si la feature 15 doit être **re-statuée** (passer son état à « à revoir »).

## Critères d'acceptation

- Sur un tuto long, la palette reste visible et utilisable pendant le scroll (desktop).
- En petit écran, repli ergonomique sans casser le layout.
- Navigation clavier opérationnelle.
