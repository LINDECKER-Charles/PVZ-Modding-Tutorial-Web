# PP-F1 · Forum — séparation stricte Brouillons / Questions

> Lot FIX-PREPROD · Domaine : Forum · Type : front (+back filtre) · Priorité : moyenne · Dépend de : — · Recoupe : [25 Refonte forum liste](./25-refonte-forum-liste.md)

## Objectif

Corriger l'affichage buggé de la bascule Brouillons / Questions : les deux vues doivent être **mutuellement exclusives** et correctes.

## Comportement cible

- Onglet **« Brouillons »** → afficher **uniquement les brouillons de l'utilisateur courant** (statut brouillon, auteur = utilisateur connecté).
- Onglet **« Questions »** → afficher **uniquement les questions publiées**.
- Un brouillon n'apparaît jamais dans « Questions » et inversement.

## Zones de code

- `front/src/app/components/forum/topic-list/topic-list.ts` + `.html`
- *Back* : endpoint de liste des topics (filtre par statut + auteur) — vérifier qu'un filtre `status`/`mine` existe, sinon l'ajouter au `TopicController`.

## Étapes d'implémentation

### Front
1. Modéliser l'onglet actif comme un état explicite (`'questions' | 'drafts'`), pas un booléen ambigu.
2. À chaque changement d'onglet, **réinitialiser la pagination** et relancer la requête avec le bon filtre (pas de fusion des deux jeux de données en mémoire).
3. « Brouillons » : n'afficher l'onglet que si l'utilisateur est connecté ; requête bornée à ses propres brouillons.
4. États vides distincts via `EmptyState` ([24](./24-design-system-composants-partages.md)) : « aucun brouillon » vs « aucune question ».
5. Persister l'onglet/filtre choisi (cf. [PP-G1](./PP-G1-gestion-langues-filtres.md), `pvzf.filters.forum.status`).

### Back (si nécessaire)
1. `GET /api/topics?status=draft&mine=true` (brouillons de l'appelant) et `?status=published` (questions) — autorisation : un utilisateur ne voit **que ses** brouillons ; les brouillons d'autrui sont exclus côté serveur (jamais un simple filtre front).
2. Pagination + projection DTO existantes réutilisées.

## Points d'attention

- **Sécurité serveur** : le filtrage des brouillons par auteur doit être appliqué **côté back**, pas seulement masqué côté front.
- Vérifier que le statut « brouillon » correspond bien à l'enum de statut des topics (cohérence avec `ContentStatus`).
- Ne pas casser le tri/recherche existants lors du changement d'onglet.

## Critères d'acceptation

- « Brouillons » liste exactement les brouillons de l'utilisateur courant, rien d'autre.
- « Questions » liste exactement les questions publiées, sans aucun brouillon.
- Le serveur refuse de renvoyer les brouillons d'un autre utilisateur.
- Pagination et états vides corrects pour chaque onglet ; choix mémorisé.
