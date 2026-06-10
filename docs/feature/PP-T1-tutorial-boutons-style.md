# PP-T1 · Tutoriel — boutons sans style sur `/<lang>/tutorial`

> Lot FIX-PREPROD · Domaine : Tutoriel · Type : front · Priorité : basse · Dépend de : — · Recoupe : [27 Hub tutoriel](./27-refonte-hub-tutoriel.md), [32 Style global](./32-style-global-charte.md)

## Objectif

Appliquer la charte aux boutons non stylés de la page curriculum : « Passer », « ↕ Réorganiser », « Bibliothèque de blocs », « Importer un module ».

## Symptôme / cause

Sur `front/src/app/components/tutorial/curriculum/curriculum.html`, ces boutons utilisent les classes `btn`/`btn-ghost`/`btn-primary` mais rendent sans style :
- `tutorial.curriculum.blockLibrary` (lien `/tutorial/blocks`, `btn btn-ghost`)
- `tutorial.transfer.import` (lien `/tutorial/import`, `btn btn-ghost`)
- `tutorial.progress.skip` (`btn btn-ghost resume-skip`)
- `tutorial.curriculum.reorderStart/reorderDone` (`btn btn-ghost reorder-toggle`)

Cause probable : les styles `.btn*` ne sont pas portés/importés dans la feuille de ce composant (styles encapsulés Angular) ou une classe locale écrase le rendu.

## Zones de code

- `front/src/app/components/tutorial/curriculum/curriculum.html` + `curriculum.css`
- Styles boutons partagés (charte) — vérifier leur disponibilité dans ce scope

## Étapes d'implémentation (front)

1. Vérifier où sont définis `.btn`, `.btn-ghost`, `.btn-primary` (global vs par composant). S'ils sont globaux, s'assurer qu'ils s'appliquent ici ; sinon importer/rejouer la charte de bouton dans `curriculum.css`.
2. Harmoniser ces boutons avec le reste du site : tailles, états **hover / focus-visible / disabled**, variantes claire/sombre.
3. Le glyphe `↕` est un caractère neutre toléré ; si rendu incohérent, le remplacer par un **SVG** `currentColor`. **Aucun émoji**.
4. Vérifier l'alignement responsive de la barre d'actions (cf. [PP-R1](./PP-R1-navbar-responsive.md)).

## Critères d'acceptation

- Les 4 boutons sont stylés comme le reste du site, en clair et sombre, avec focus visible.
- Aucun émoji ; alignement correct sur petits écrans.
