# PP-S2 · Interactions — pseudos cliquables vers le profil public

> Lot FIX-PREPROD · Domaine : Interactions sociales · Type : front · Priorité : moyenne · Dépend de : [PP-S1](./PP-S1-profil-prive-message.md) · Recoupe : [25 Refonte forum liste](./25-refonte-forum-liste.md), [27 Hub tutoriel](./27-refonte-hub-tutoriel.md)

## Objectif

Rendre les **pseudos utilisateur cliquables** (lien vers le profil public) là où ils ne le sont pas encore.

## Endroits concernés

- **Cards de la liste des questions** : `components/forum/topic-card/topic-card.html` — le nom auteur (~ligne 78) est affiché en texte ; seul l'**avatar** est cliquable. Rendre le **pseudo** cliquable aussi.
- **Dans un tutoriel**, là où l'auteur a son pseudo : `components/tutorial/lesson-detail/`, `components/tutorial/module-detail/`.

## Zones de code

- `front/src/app/components/forum/topic-card/topic-card.html`
- `front/src/app/components/tutorial/lesson-detail/`, `module-detail/`
- Cible : route profil public `/<lang>/profil/<slug>` (via pipe `locLink`)

## Étapes d'implémentation (front)

1. Envelopper le pseudo dans un lien (`routerLink` + `locLink`) vers le profil public, en réutilisant le `slug` déjà disponible (l'avatar l'utilise).
2. Style de lien cohérent (hover/focus-visible), sans casser la mise en page des métadonnées auteur.
3. Si le slug n'est pas présent dans le DTO à un endroit, l'ajouter côté back (léger).
4. Comportement en cas de profil privé : la navigation aboutit à l'écran « profil privé » de [PP-S1](./PP-S1-profil-prive-message.md).
5. **a11y** : lien focusable, libellé explicite (`aria-label` « Voir le profil de <pseudo> » si utile).

## Points d'attention

- Mutualiser un petit composant/lien auteur réutilisable plutôt que dupliquer le markup à chaque endroit.
- Éviter les liens imbriqués (le pseudo dans une card déjà cliquable vers le sujet → arrêter la propagation du clic).

## Critères d'acceptation

- Les pseudos sont des liens vers le profil public sur les cards de questions et dans les tutoriels.
- Navigation clavier OK ; pas de lien imbriqué cassant la card.
- Un profil privé mène à l'écran dédié (PP-S1).
