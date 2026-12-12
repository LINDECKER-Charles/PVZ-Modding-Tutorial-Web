# 25 · Refonte Forum (liste) — design + complétion

> Phase 1 — Feature (refonte design) · Dépend de : [24 Design-system](24-design-system-composants-partages.md) · Réf. design : `design/pages/forum-page.jsx`, `design/Forum.html`

## Objectif

Appliquer le nouveau design à la **liste du forum** (`/forum`, `TopicListComponent` + `topic-card`) et implémenter les éléments présents dans la maquette mais absents du code, **sans régresser** les acquis (vote, tri, filtres tag/langue, brouillons).

## À implémenter (présent dans le DESIGN, manquant dans le code)

- **Carte de sujet refondue** (`topic-card`) : en-tête avec pills de type + badges d'état riches (`pinned`, `locked`, `resolved`, **`hot U+1F525`**), extrait, tags, footer avec compteurs illustrés.
- **Compteur de vues** (U+1F441) sur la carte → *implication backend* : `viewCount` à exposer sur `TopicListItem` (présent seulement sur `TopicDetail`).
- **Upvote inline cliquable** sur la carte (`UpInline`, état « mine ») → *backend* : exposer `myVote` par item de liste.
- **Badge « Hot U+1F525 »** + tri « Hot » exposé en UI → *backend* : définir le calcul `isHot` (le tri `'Hot'` existe déjà dans `TopicSort`).
- **Drapeau de langue** + chip catégorie illustrée sur la carte.
- **Pagination numérotée** (composant 24) en remplacement du prev/next.
- **Skeleton en forme de cartes** (composant 24) au lieu de lignes plates.
- **Double état vide** (composant 24) : « aucun sujet » (CTA créer) vs « aucun résultat pour ces filtres ».
- **Onglets avec compteurs** (All topics N / My drafts N) + **bouton clear (✕)** dans la recherche.
- **Hero `PageHead`** (ciel + soleil, kicker « U+1FAA7 Community »).
- **Segment de filtre par type** (All / Questions / Tutorials) — *décision produit* : le code force `type='question'` (séparation volontaire forum/tutoriels). À confirmer avant d'exposer.

## À préserver (présent dans le code, absent du design)

Filtre **par tag actif** (chip removable), filtre **« masquer les résolues »**, **filtre langue de contenu** branché backend (persistance localStorage, sync langue UI), **skeleton temporisé** (anti-flash), **« Mes brouillons » scopé serveur**, **gating `canCreate`** (compte gelé), **i18n** complète.

## Fichiers impactés

- `front/src/app/components/forum/topic-list/` + `topic-card/`
- `front/src/app/models/forum/forum.model.ts` (champs `viewCount`, `myVote`, `isHot` sur `TopicListItem`)
- Backend : `TopicListItem` DTO + tri Hot (si retenu)

## Points d'attention

- **Backend optionnel** : vues/hot/myVote nécessitent des champs DTO ; livrables séparément si on veut d'abord le visuel (afficher 0/masquer tant que non fourni).
- **Décision produit** sur le segment type (tutoriels dans le forum ?) avant implémentation.
- **i18n / thèmes / a11y** : aucun texte en dur ; cartes navigables clavier.

## Critères d'acceptation

- La liste reflète la maquette (cartes, badges, hero, pagination numérotée, états vides différenciés).
- Vote, tri, filtres tag/langue, brouillons et gating restent fonctionnels.
- Vues / Hot / upvote inline affichés dès que le backend les expose.
