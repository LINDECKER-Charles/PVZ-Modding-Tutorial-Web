# 20 · Modération — messages privés et images d'un utilisateur

> Phase 1 — Feature · Dépend de : [05 Rôle modérateur](./05-role-moderateur.md), [03 Messagerie](./03-messagerie.md), [01 Upload images](./01-upload-images-forum-tuto.md) · Débloque : —

## Objectif

Donner à la **modération** la possibilité de consulter, sur la fiche d'un utilisateur : les **messages privés** qu'il a postés, et un **onglet listant toutes les images qu'il a uploadées** (forum, tuto, MP, avatar).

## État existant

- Feature 05 : rôle `MODDER`/`ADMIN`, file de modération, gestion de contenu utilisateur, audit log.
- Feature 03/16 : messages privés (texte + photos).
- Feature 01/02/18 : images uploadées (forum, tuto, MP, avatar).

## Dépendances

- **Amont** : 05 (modération + autorisation), 03 (messages), 01 (uploads). 16/18 enrichissent les données listées.
- **Aval** : aucune.

## Étapes principales

### Backend
1. Endpoint `GET /api/admin/users/{id}/messages` (réservé `ModderPolicy`) : liste paginée des messages envoyés par l'utilisateur, avec contexte de conversation. **Lecture seule.**
2. Endpoint `GET /api/admin/users/{id}/media` : agrège toutes les images uploadées par l'utilisateur (forum, tuto, MP, avatar) avec source, date et lien vers la ressource.
3. Tracer ces consultations dans l'audit log (accès à des données privées par un modérateur).
4. Respecter la hiérarchie `CanActOn` : un MODDER ne peut pas inspecter un ADMIN/SUPER_ADMIN.

### Frontend
1. Sur la fiche admin d'un utilisateur : onglet **« Messages »** (fil consultable, lecture seule, action de modération possible via feature 05) et onglet **« Images »** (galerie avec source + lien).
2. Pagination + filtres (par source, par date).

## Fichiers impactés

- `back/API Layer/Controllers/Admin/` (endpoints messages + media)
- `back/Infrastructure/Services/Application/` (agrégation cross-sources)
- `front/src/app/components/admin/` (onglets fiche utilisateur)

## Points d'attention

- **Confidentialité / éthique** : accès à des **messages privés** = donnée très sensible. Strictement `MODDER`+, **tracé systématiquement** dans l'audit, et idéalement mentionné dans la politique de confidentialité (feature 07). Justification d'accès recommandée.
- **Hiérarchie** : `CanActOn` empêche l'inspection d'un rôle égal/supérieur.
- **Lecture seule** : la modération consulte ; les actions (masquage/suppression/gel) passent par la feature 05.
- **Performance** : agrégation multi-sources paginée, pas de chargement complet en mémoire.
- **RGPD** : cet accès doit être encadré et auditable.

## Critères d'acceptation

- Un modérateur consulte les messages privés et la galerie d'images d'un utilisateur.
- Chaque consultation est journalisée dans l'audit log.
- Un MODDER ne peut pas inspecter un ADMIN/SUPER_ADMIN.
- Les vues sont paginées et en lecture seule.
