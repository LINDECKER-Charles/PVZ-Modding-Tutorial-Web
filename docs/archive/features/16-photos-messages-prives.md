# 16 · Photos dans les messages privés

> Phase 1 — Feature · Dépend de : [03 Messagerie](./03-messagerie.md), [01 Upload images](./01-upload-images-forum-tuto.md) (+ [02 Sharp](./02-sharp-formats-alternatifs-seo.md)) · Débloque : —

## Objectif

Permettre d'**envoyer des photos** dans les messages privés (en plus du texte), avec aperçu et réception temps réel.

## État existant

- Feature 03 : entités `Conversation`/`Message`, `MessagingService`, hub SignalR.
- Feature 01/02 : pipeline d'upload sécurisé + génération de formats alternatifs (WebP/AVIF).

## Dépendances

- **Amont** : 03 (messagerie) et 01 (upload). 02 optionnel mais recommandé (optimisation des images de message).
- **Aval** : feature 20 (modération) pourra lister ces images ; feature 13 (charge) inclut l'upload en MP.

## Étapes principales

### Backend
1. Étendre `Message` : autoriser un message **image** (champ `ImageUrl`/`MediaJson`, `Type` texte|image) ou une pièce jointe associée.
2. Endpoint d'upload de média de message : `POST /api/messages/{conversationId}/images` (multipart) → réutilise `IFileUploadService` + `ImageProcessingService` (feature 02), stockage `uploads/messages/{conversationId}`.
3. Pousser le message-image via SignalR au destinataire ; notifier hors-ligne (feature 04).
4. Autorisation : seuls les membres de la conversation peuvent uploader/voir.

### Frontend
1. Bouton « joindre une photo » dans le champ de saisie (réutilise le composant `image-upload` de la feature 01).
2. Rendu de l'image dans le fil (vignette + ouverture plein écran), via `<picture>` (feature 02).
3. Barre de progression + gestion d'échec.

## Fichiers impactés

- `back/Domain/Entities/Users/Message.cs` (+ migration)
- `back/API Layer/Controllers/` (`MessagingController`)
- `back/Infrastructure/Services/Application/` (messagerie) + `External/Upload/`
- `front/src/app/components/.../messaging/` + `services/request/`

## Points d'attention

- **Sécurité** : mêmes garde-fous que l'upload forum/tuto (magic-number, MIME, taille, RateLimit) ; un compte gelé (feature 05) ne peut pas envoyer d'image.
- **Confidentialité** : les médias de MP ne doivent pas être devinables/énumérables (noms GUID, contrôle d'accès au service — ne pas se reposer sur l'obscurité de l'URL si les fichiers sont servis en statique : envisager un endpoint protégé).
- **Nettoyage** : suppression des médias à la suppression de la conversation/du message.
- **Quota** : limite de taille/nombre par message.

## Critères d'acceptation

- Un membre d'une conversation envoie une photo, reçue en temps réel par l'autre.
- L'image est optimisée (WebP/AVIF) et s'ouvre en grand.
- Un non-membre ne peut pas accéder au média.
- Un compte gelé ne peut pas envoyer de photo.
