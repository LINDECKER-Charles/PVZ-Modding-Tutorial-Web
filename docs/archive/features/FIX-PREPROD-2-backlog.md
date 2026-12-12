# FIX-PREPROD-2 — 2ᵉ lot de correctifs avant pré-prod

> Deuxième vague de correctifs (après [FIX-PREPROD](./FIX-PREPROD-backlog.md)), issue de la revue du dashboard et des fixes précédents. Bloc **à part**, à solder avant la pré-prod (07→10) et les tests.
>
> **Index du lot** : chaque `PP2-*` a sa **fiche d'implémentation détaillée** dédiée (liens ci-dessous), à donner telle quelle à Claude Code.
>
> Réf. : [plan global](../PLAN-IMPLEMENTATION-GLOBAL.md) · [diagramme](../diagramme-dependances.md) · [1er lot FIX-PREPROD](./FIX-PREPROD-backlog.md)

## Principe directeur (rappel, non négociable)

Propre, ergonomique, charté, **sans émoji** (SVG `currentColor` / sprites PvZ), **i18n**, **a11y**, **feedback** clair. Réutiliser les composants partagés ([24](./24-design-system-composants-partages.md)).

## Note de cadrage

- La **grosse refonte des traductions de module** demandée en même temps que ce lot est traitée **comme une feature** : [37 · Traduction de module par copie liée](./37-traduction-module-par-copie.md) (remplace [PP-T3](./PP-T3-traduction-mini-cours.md)).
- L'**explorateur de fichiers wwwroot** est également une **feature** : [38 · Explorateur de fichiers wwwroot](./38-storage-explorateur-fichiers.md).
- Le présent bloc ne contient que des **correctifs**.

---

## PP2-P1 · Photo de profil absente sur le profil public (re-fix)

Le profil public affiche encore l'**initiale** au lieu de la PDP (point non corrigé de [PP-P1](./PP-P1-photo-profil-manquante.md)). Vérifier le passage du `slug` à `app-avatar` / le markup du profil public et la résolution d'URL. → **Fiche** : [PP2-P1](./PP2-P1-pdp-profil-public.md)

## PP2-U1 · Masquer la barre de recherche globale (nav)

Retirer l'affichage de la barre de recherche de la nav (desktop + tiroir mobile), **en gardant** le code et l'endpoint. Cible : recherche **globale (nav)** uniquement. → **Fiche** : [PP2-U1](./PP2-U1-masquer-barre-recherche-nav.md)

## PP2-F1 · Doublon de PDP sur la card de question

La card affiche **deux fois** l'avatar de l'auteur : un `app-avatar` autonome **plus** `app-author-link` (qui contient déjà un avatar). Retirer l'avatar autonome. → **Fiche** : [PP2-F1](./PP2-F1-doublon-pdp-card-question.md)

## PP2-F2 · Boutons de commentaire « téléverser » / « annuler » sans style

Les boutons `ghost-btn`/`primary-btn`/`compact-btn` du composer de commentaires et du panneau d'upload ne sont pas stylés dans leur scope. Appliquer la charte. → **Fiche** : [PP2-F2](./PP2-F2-boutons-commentaire-style.md)

## PP2-I1 · Upload : ne pas conserver le format brut après conversion

Après génération des dérivés WebP, l'original brut (`x.png`) est toujours conservé inutilement. Le supprimer après conversion réussie (résilience : garder l'original si la conversion échoue). → **Fiche** : [PP2-I1](./PP2-I1-upload-suppression-format-brut.md)

---

## Récapitulatif

| # | Fix | Domaine | Type | Priorité | Fiche |
|---|-----|---------|------|----------|-------|
| PP2-P1 | PDP absente sur le profil public (re-fix) | Photo de profil | front (+back) | haute | [fiche](./PP2-P1-pdp-profil-public.md) |
| PP2-U1 | Masquer la barre de recherche globale (nav) | UI / Nav | front | moyenne | [fiche](./PP2-U1-masquer-barre-recherche-nav.md) |
| PP2-F1 | Doublon de PDP sur la card de question | Forum | front | moyenne | [fiche](./PP2-F1-doublon-pdp-card-question.md) |
| PP2-F2 | Boutons commentaire (téléverser/annuler) sans style | Forum | front | basse | [fiche](./PP2-F2-boutons-commentaire-style.md) |
| PP2-I1 | Upload : suppression du format brut après conversion | Upload / Stockage | back | moyenne | [fiche](./PP2-I1-upload-suppression-format-brut.md) |

**Rappel** : un fix n'est « fait » que s'il est propre, ergonomique, sans émoji, traduit, accessible et responsive.
