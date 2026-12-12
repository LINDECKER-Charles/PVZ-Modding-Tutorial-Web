# 05 · Rôle modérateur

> Phase 1 — Feature · Dépend de : [04 Notifications](./04-notifications.md) · Débloque : —

## Objectif

Donner au rôle **modérateur** les moyens de modérer le contenu : **supprimer/masquer** des commentaires (et topics) et **geler un compte** (l'utilisateur gelé ne peut plus rien faire).

## État existant (largement présent)

- `Domain/Authorization/Roles.cs` : rôles `USER`, `BANNED`, `MODDER`, `ADMIN`, `SUPER_ADMIN` + `ModderPolicy` + `CanActOn(actor, target)` (l'acteur doit surclasser strictement la cible).
- File de modération admin + gestion de contenu utilisateur déjà livrées (`AdminController`, `AdminAuditLogController`, commits `feat(front/admin): file de modération`).
- Soft-delete des topics déjà en place (`feat(front/forum): vote, tri et soft-delete des topics`).

→ La feature consiste surtout à **exposer ces capacités au rôle `MODDER`** (et pas seulement admin) et à câbler le **gel de compte**.

## Dépendances

- **Amont** : feature 04 (notifier l'utilisateur d'un masquage/gel).
- **Aval** : impacte la messagerie (un gelé ne peut plus écrire) et le forum.

## Étapes principales

### Backend
1. Autoriser les endpoints de modération avec `ModderPolicy` (et plus seulement `AdminPolicy`) là où c'est pertinent : masquer/supprimer commentaire & topic.
2. **Masquer vs supprimer** : ajouter un état « masqué » (visible seulement par staff) distinct du soft-delete, si pas déjà présent. Champ `HiddenByUserId` + `HiddenReason`.
3. **Gel de compte** : action `freeze`/`unfreeze` → passe le rôle de l'utilisateur à `BANNED` (rang 0) ; un middleware/guard bloque toute action mutante pour `BANNED`. Utiliser `CanActOn` pour interdire qu'un MODDER gèle un ADMIN.
4. Journaliser chaque action dans l'audit log existant (`AdminAuditLogController`).
5. Émettre une **notification** à l'utilisateur concerné (feature 04).

### Frontend
1. Boutons de modération (masquer/supprimer/gel) visibles selon le rôle (`MODDER`+), sur commentaires/topics/profils.
2. Modale de confirmation avec motif obligatoire.
3. État « contenu masqué par la modération » côté lecteur.
4. Bandeau « compte gelé » et désactivation des actions pour l'utilisateur banni.

## Fichiers impactés

- `back/API Layer/Controllers/Forum/` (autorisation `ModderPolicy`, masquage)
- `back/API Layer/Controllers/Admin/` + `Users/` (freeze/unfreeze)
- `back/Domain/Entities/Forum/Comment.cs`, `Topic.cs` (champs masquage si absents)
- `back/Infrastructure/Services/` (logique modération + garde BANNED)
- `front/src/app/components/forum/`, `.../admin/`, `.../user/`
- `front/src/app/guards/` (cacher les actions selon rôle)

## Points d'attention

- **Hiérarchie** : toujours passer par `CanActOn` — un MODDER ne doit pas pouvoir geler/agir sur un MODDER, ADMIN ou SUPER_ADMIN.
- **Défense en profondeur** : le contrôle d'accès est côté serveur ; le front ne fait que cacher les boutons.
- **Réversibilité** : gel = réversible (unfreeze restaure le rôle précédent — stocker l'ancien rôle).
- **Token** : invalider/rafraîchir le token d'un utilisateur gelé pour appliquer immédiatement la restriction.
- **Audit** : toute action modérateur tracée (qui, quoi, pourquoi, quand).

## Critères d'acceptation

- Un MODDER masque et supprime un commentaire ; l'auteur est notifié.
- Un MODDER gèle un USER : celui-ci ne peut plus poster, voter, ni envoyer de message.
- Un MODDER ne peut pas agir sur un autre MODDER/ADMIN.
- Toutes les actions apparaissent dans l'audit log.
