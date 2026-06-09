# 15 · Menu d'outils sticky dans l'éditeur de tutoriel

> Phase 1 — Feature · Dépend de : refacto terminé (éditeur de leçon existant) · Débloque : —

## Objectif

Rendre **sticky** (collant au scroll) le menu/palette d'ajout de blocs de l'éditeur de leçon, pour qu'un auteur écrivant un **long tutoriel** garde la palette à portée sans avoir à remonter en haut de page.

## État existant

- Éditeur de leçon + bibliothèque de blocs déjà livrés (commit `feat(front/tutorial): refonte éditeur de leçon et bibliothèque de blocs`).
- Bloc de contenu : markdown, code, vidéo, image/gallery, compare, callout.

## Dépendances

- **Amont** : éditeur existant. Front-only, aucune dépendance backend.
- **Aval** : aucune. Indépendant — réalisable à tout moment.

## Étapes principales

1. Repérer le composant de la palette d'ajout de blocs dans `components/tutorial/`.
2. Rendre la palette **sticky** : `position: sticky` (barre supérieure de l'éditeur) **ou** panneau latéral collant (`top` sous le header), selon la mise en page actuelle.
3. Gérer le cas mobile (la palette ne doit pas masquer le contenu — repli en barre d'action en bas, ou bouton « + » flottant).
4. Conserver l'insertion **à la position du curseur / du bloc actif** (le sticky ne doit pas casser la logique « ajouter ici »).

## Fichiers impactés

- `front/src/app/components/tutorial/` (composant éditeur + palette)
- Styles associés (SCSS/tokens de thème)

## Points d'attention

- **z-index / chevauchement** : la barre sticky ne doit pas passer sous/au-dessus d'autres éléments fixes (header, toaster).
- **Accessibilité** : focus clavier et ordre de tabulation préservés (vérifié en feature 12) ; la palette reste atteignable au clavier.
- **Responsive** : comportement distinct desktop/mobile (feature 22).
- **Thèmes** : respecter les tokens clair/sombre.

## Critères d'acceptation

- Sur un long tuto, la palette d'ajout de blocs reste visible au scroll.
- L'insertion d'un bloc se fait toujours au bon endroit.
- Comportement correct et non intrusif sur mobile.
