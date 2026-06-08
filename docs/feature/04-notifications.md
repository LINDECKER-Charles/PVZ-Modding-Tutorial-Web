# 04 · Système de notifications

> Phase 1 — Feature · Dépend de : refacto terminé · Débloque : [03 Messagerie](./03-messagerie.md), [05 Rôle modérateur](./05-role-moderateur.md)

## Objectif

Notifier les utilisateurs des événements qui les concernent (réponse à une question, vote, nouveau message, action de modération…), avec un **centre de notifications** et une **réception temps réel**.

## État existant (largement scaffolté)

- `Domain/Entities/Users/Notification.cs` : entité complète (`UserId`, `Type`, `Message`, `Link`, `IsRead`, `CreatedAt`).
- `User.Notifications` : collection déjà mappée.
- `NotificationHub` (SignalR) + `CustomUserIdProvider` + `MapHub(...)` : transport temps réel déjà câblé.
- `AddSignalR()` enregistré.

→ **Le gros est en place** : il reste la couche service/API, l'émission depuis les événements métier, et le front.

## Dépendances

- **Amont** : refacto terminé.
- **Aval** : features 03 (messagerie) et 05 (modération) émettent des notifications via ce système.

## Étapes principales

### Backend
1. `INotificationService` / `NotificationService` (via repository) :
   - `Notify(userId, type, message, link)` → persiste + push SignalR si connecté.
   - Lister (paginé), compter les non-lues, marquer comme lue(s), tout marquer lu.
2. `NotificationController` :
   - `GET /api/notifications`, `GET /api/notifications/unread-count`, `POST /api/notifications/{id}/read`, `POST /api/notifications/read-all`.
3. Définir un **enum/catalogue de types** (`FORUM_REPLY`, `VOTE`, `NEW_MESSAGE`, `MODERATION`, `FRIEND_REQUEST`…) — clés i18n côté front, pas du texte en dur.
4. Brancher l'émission aux événements existants : réponse sur un topic, vote, demande d'ami, etc. (idéalement via un point d'extension / événements de domaine pour éviter le couplage).

### Frontend
1. `notification.service.ts` : REST + abonnement SignalR (`/api/hubs/notification`).
2. Cloche dans le header avec badge non-lus + dropdown liste.
3. Page « toutes les notifications » paginée.
4. Préférences (optionnel) : activer/désactiver certains types.

## Fichiers impactés

- `back/Infrastructure/Services/Application/` (`NotificationService`) + `Repositories/`
- `back/API Layer/Controllers/` (`NotificationController`)
- `back/API Layer/Hubs/NotificationHub.cs` (méthodes de push)
- Points d'émission : services Forum, Users (friend request), etc.
- `front/src/app/services/request/` + `components/shared/` (cloche) + page notifications

## Points d'attention

- **Texte i18n** : `Notification.Message` ne doit pas figer une langue. Stocker un `Type` + des paramètres et traduire côté front (sinon la feature 10 échouera).
- **Découplage** : préférer des événements de domaine plutôt qu'appeler `NotificationService` partout en dur.
- **Volume** : pagination + purge des vieilles notifications lues (job).
- **Temps réel** : un seul hub partagé avec la messagerie (feature 03) ; groupes par `userId`.
- **Sécurité** : un utilisateur ne voit que ses propres notifications.

## Critères d'acceptation

- Une réponse à ma question génère une notification reçue en temps réel (cloche + badge).
- Le compteur de non-lues est exact et se met à jour.
- Les messages de notification sont traduits selon la langue de l'utilisateur.
