# 01 · Upload d'images (Forum + Tutoriel)

> Phase 1 — Feature · Dépend de : refacto terminé · Débloque : [02 Sharp/SEO](./02-sharp-formats-alternatifs-seo.md), [09 SEO](./09-preprod-seo.md)

## Objectif

Permettre aux utilisateurs d'uploader des images dans le **forum** (questions, commentaires) et dans les **tutoriels** (blocs `image`/`gallery`/`compare`), au lieu de coller uniquement des URLs externes.

## État existant (à réutiliser, ne pas réécrire)

- `Infrastructure/Services/External/Upload/FileUploadService.cs` : upload générique avec validation par magic-number (PNG/JPEG/GIF/WebP/PDF), cross-check MIME, limite de taille. **C'est la base.**
- `ITutorialMediaUploadService` / `TutorialMediaUploadService` et `IUserUploadService` / `UserUploadService` : déjà en place pour les médias tuto et les photos de profil.
- `ContentBlock.ImagesJson` : champ déjà prévu (`[{ url, caption, alt }]`, 1 entrée pour `image`, 1..12 pour `gallery`) + `CompareBeforeUrl/AfterUrl`.
- `wwwroot/uploads/` : dossier de stockage (sous-dossier `profile-pictures` déjà utilisé).
- Front : `lesson.service.ts` et `user-request.service.ts` font déjà du `FormData`.

## Dépendances

- **Amont** : refacto terminé (contrat d'erreur `ProblemDetails`, extraction `userId`).
- **Aval** : la feature 02 (Sharp) se branche sur le point d'écriture des images de cette feature.

## Étapes principales

### Backend
1. Créer un dossier de stockage par usage : `uploads/forum/{topicId}` et `uploads/tutorial/{lessonId}` (génération de nom GUID déjà gérée par `FileUploadService`).
2. Ajouter un `IForumMediaUploadService` calqué sur `TutorialMediaUploadService` (réutilise `IFileUploadService`).
3. Endpoints :
   - `POST /api/forum/topics/{id}/images` et `.../comments/{id}/images` (multipart) → renvoie `{ url, alt }`.
   - Côté tuto, l'upload alimente `ContentBlock.ImagesJson` via le `LessonController` existant.
4. Quotas : limite de taille (déjà paramétrable), nombre max d'images par topic/lesson, extensions autorisées (`.png .jpg .jpeg .webp .gif`).
5. Suppression : nettoyer les fichiers orphelins lors du soft-delete d'un topic/lesson (job ou suppression directe).

### Frontend
1. Composant partagé `image-upload` dans `components/shared/` (drag & drop + preview + barre de progression).
2. Brancher dans l'éditeur de forum (création question/commentaire) et l'éditeur de leçon (blocs `image`/`gallery`/`compare`).
3. Champ **texte alternatif obligatoire** à la sélection (préparé pour la feature 02 — voir note ci-dessous).

## Fichiers impactés

- `back/Infrastructure/Services/External/Upload/` (nouveau `ForumMediaUploadService`)
- `back/API Layer/Controllers/Forum/` + `.../Tutorial/LessonController.cs`
- `back/API Layer/Dtos/` (DTO réponse upload)
- `front/src/app/components/shared/` (composant upload)
- `front/src/app/components/forum/`, `.../tutorial/`
- `front/src/app/services/request/` (méthodes upload)

## Points d'attention

- **Sécurité** : conserver la validation magic-number + MIME ; ne jamais faire confiance au `Content-Type` client seul (déjà géré).
- **Autorisation** : seul l'auteur (ou MODDER+) peut uploader/supprimer sur sa ressource.
- **Limite d'abus** : `RateLimit` sur les endpoints d'upload.
- **Chemins** : renvoyer des chemins relatifs (`uploads/...`) servis par `UseStaticFiles`, pas de chemins absolus.
- **Couplage feature 02** : l'`alt`/description sera demandé ici ; prévoir dès maintenant le champ dans le DTO et le formulaire.

## Critères d'acceptation

- Un utilisateur peut joindre une image à une question, un commentaire et un bloc de leçon.
- Les fichiers non-images ou renommés sont rejetés (test magic-number).
- L'image s'affiche après upload, avec son `alt`.
- La suppression de la ressource supprime les fichiers associés.
