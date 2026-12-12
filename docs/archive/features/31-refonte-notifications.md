# 31 · Refonte Notifications — design + complétion

> Phase 1 — Feature (refonte design) · Dépend de : [24 Design-system](24-design-system-composants-partages.md) · Lié à : [04 Notifications](04-notifications.md) · Réf. design : `design/pages/notifications.jsx`, `design/Notifications.html`

## Objectif

Appliquer le design au **centre de notifications** (`/notifications`, `NotificationsListComponent`) et combler les écarts, **sans casser** l'architecture i18n (`notification-text.pipe`, pas de HTML en dur), le temps réel SignalR et la sync du compteur cloche.

## À implémenter (présent dans le DESIGN, manquant dans le code)

- **Barre de filtres par type** (segments All / Unread (compteur) / Mentions / Replies / Reactions / Messages / Moderation) → *implication backend* : filtrage serveur par `type`/`isRead` (la pagination à 20 rend le filtrage front insuffisant).
- **Pastille d'icône colorée par type** (`NotifPastille`) : reply→bubble, reaction→sun, upvote→▲, accepted→gold-badge, mention→@, message→U+2709, mod→panneau, announce→warning.
- **Groupes temporels** (en-têtes Today / Yesterday / Earlier) — calcul front depuis `createdAt`.
- **Actions par ligne** : marquer lu (✓) et **supprimer** (✕) → *backend* : `DELETE /notifications/{id}` (n'existe pas ; seul `clearAll` est exposé). Le marquage lu unitaire existe déjà.
- **`RoleTag` de l'acteur** → *backend* : ajouter `actorRole` (+ `actorName`/`actorSlug`) au `NotificationDto`.
- **En-tête de page illustré `PageHead`** (kicker « U+1F514 Activity », lead, bouton « Mark all read »).
- **États riches** (composant 24) : skeletons, error+retry, empty global (« You're all caught up! ») **et empty par filtre** (« Nothing under this filter »).
- **Pagination numérotée** (composant 24) + « Showing X–Y of N ».

## À préserver (présent dans le code, absent du design)

**Architecture i18n par type** (`notification-text.pipe`, clés `notifications.types.<type>` + interpolation `metadataJson`) — **ne PAS introduire de HTML en dur** comme la maquette ; dériver l'icône du `type`. **Sync store** (compteur cloche) à chaque mutation, **temps réel SignalR**, **cloche header** avec aperçu, **confirmation avant clear all**, types de modération réels (`content_hidden`, `account_frozen`, `account_unfrozen`).

## Fichiers impactés

- `front/src/app/components/user/notifications/`, `notification-bell/`
- `front/src/app/pipes/notification-text.pipe.ts` (mapping icône par type)
- `front/src/app/models/user/notification.model.ts` (`actorRole`…)
- Backend : `actorRole` sur DTO, filtrage par type, `DELETE /notifications/{id}`

## Points d'attention

- **i18n d'abord** : enrichir le mapping type→icône/texte plutôt que rendre du HTML brut (compat ngx-translate impérative).
- **Filtrage** : préférer un paramètre serveur (pas un filtre front sur page partielle).
- **Mapper** les types de modération réels du backend sur les pastilles design.
- **thèmes / a11y** maintenus.

## Critères d'acceptation

- La page reflète la maquette (filtres, pastilles d'icônes, groupes temporels, actions par ligne, PageHead, pagination numérotée, états mascottés).
- L'i18n par type, le temps réel et la sync cloche restent intacts.
- Filtrage par type, suppression unitaire et RoleTag fonctionnent dès endpoints disponibles.
