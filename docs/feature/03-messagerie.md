# 03 · Messagerie entre utilisateurs

> Phase 1 — Feature · Dépend de : [04 Notifications](./04-notifications.md) (idéalement) · Débloque : [13 Tests de charge](./13-test-charge.md)

## Objectif

Permettre aux utilisateurs de s'envoyer des **messages privés** (conversations 1-à-1), avec historique persistant et réception en temps réel.

## État existant

- `Domain/Entities/Users/FriendRequest.cs` : relation d'amitié (sender/getter, `IsAccepted`) → base pour autoriser/filtrer la messagerie (amis uniquement ? ou tous ?).
- `API Layer/Hubs/NotificationHub.cs` + `app.MapHub<NotificationHub>("/api/hubs/notification")` + `CustomUserIdProvider` : infra SignalR temps réel déjà câblée.
- `AddSignalR()` enregistré dans `Program.cs`.

## Dépendances

- **Amont** : feature 04 (notifications) — un nouveau message déclenche une notification ; le hub temps réel est partagé.
- **Aval** : feature 13 (tests de charge) cible SignalR.

## Étapes principales

### Backend
1. Entités : `Conversation` (ou paire d'utilisateurs) + `Message` (`SenderId`, `ConversationId`, `Body`, `CreatedAt`, `ReadAt?`). Migration EF.
2. `IMessagingService` / `MessagingService` (via repository, conforme au refacto) :
   - Démarrer/retrouver une conversation entre deux utilisateurs.
   - Envoyer un message, lister les conversations (paginées), lister les messages d'une conversation (paginés), marquer comme lu.
3. `MessagingController` :
   - `GET /api/messages/conversations`, `GET /api/messages/conversations/{id}`, `POST /api/messages`, `POST /api/messages/{id}/read`.
4. Temps réel : pousser le message via `NotificationHub` (ou un `MessageHub` dédié) au destinataire connecté (`CustomUserIdProvider`).
5. Émettre une **notification** (feature 04) si le destinataire est hors-ligne.

### Frontend
1. Service `messaging.service.ts` (REST + connexion SignalR).
2. UI : liste des conversations + fil de discussion + champ de saisie + indicateur « lu / non lu ».
3. Badge de messages non lus (réutilise le centre de notifications de la feature 04).

## Fichiers impactés

- `back/Domain/Entities/Users/` (`Conversation`, `Message`)
- `back/Migrations/`
- `back/Infrastructure/Services/Application/` + `Repositories/`
- `back/API Layer/Controllers/` (`MessagingController`)
- `back/API Layer/Hubs/` (réutilise/étend `NotificationHub`)
- `front/src/app/components/user/` ou nouveau module `messaging`
- `front/src/app/services/request/`

## Points d'attention

- **Politique d'accès** : décider si la messagerie est ouverte à tous ou réservée aux amis (`FriendRequest.IsAccepted`). Prévoir le **blocage** d'un utilisateur.
- **Modération** : les messages doivent être actionnables par la feature 05 (signalement, masquage) et un utilisateur gelé (BANNED) ne peut plus envoyer.
- **Sécurité** : un utilisateur ne lit/écrit que dans ses propres conversations (vérif côté service, pas côté front).
- **Anti-spam** : `RateLimit` sur l'envoi.
- **Temps réel** : groupes SignalR par `userId` ; gérer la reconnexion.

## Critères d'acceptation

- Deux utilisateurs échangent des messages persistés et reçus en temps réel.
- Les non-lus sont comptés et remis à zéro à l'ouverture.
- Un utilisateur ne peut pas accéder à une conversation dont il n'est pas membre.
- Un compte gelé (feature 05) ne peut plus envoyer de message.
