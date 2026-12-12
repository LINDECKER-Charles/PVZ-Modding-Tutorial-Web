# 40 · Storage — organisation des uploads par utilisateur

> Phase 1 — Feature · Dépend de : [01 Upload images](./01-upload-images-forum-tuto.md), [16 Photos messages privés](./16-photos-messages-prives.md), [18 Avatars formats alternatifs](./18-avatars-formats-alternatifs.md), [20 Modération images utilisateur](./20-moderation-messages-images-utilisateur.md), [38 Explorateur de fichiers](./38-storage-explorateur-fichiers.md) · Débloque : audit de compte simplifié

## Objectif

Réorganiser l'arborescence des uploads pour regrouper **tous les fichiers d'un utilisateur sous un dossier dédié** (`uploads/users/{userId}/…`) plutôt que par type de média. Objectif métier : pouvoir **auditer un compte d'un coup d'œil** (un seul dossier = tout ce que la personne a uploadé), ce qui simplifie le recoupage lors d'un **signalement** ([34](./34-systeme-signalement.md)) ou d'une action de **modération** ([20](./20-moderation-messages-images-utilisateur.md)), et rend le hublot ([38](./38-storage-explorateur-fichiers.md)) lisible.

## État existant

Les uploads sont aujourd'hui rangés **par type**, sans porter l'identité de l'auteur dans le chemin :

| Source | Dossier actuel | Nommage | Service |
|---|---|---|---|
| Avatar / PDP | `uploads/profile-pictures/` | `{userId}_pdp.<ext>` (+ dérivés WebP) | `UserUploadService` |
| Images forum | `uploads/forum-media/` | `{guid}.<ext>` (+ dérivés WebP) | `ForumMediaUploadService` |
| Médias mini-cours | `uploads/lesson-media/` | `{guid}.<ext>` (+ dérivés WebP) | `TutorialMediaUploadService` |
| Photos messages privés | `uploads/messages/` | `{guid}.<ext>` | `MessagingService` |

Constats clés :

- Seul l'avatar porte l'`userId` (dans le nom). **Forum / lesson / messages sont nommés par GUID** et ne connaissent pas leur auteur : les services `*UploadService.UploadAsync(...)` ne reçoivent pas l'`userId`.
- Les chemins relatifs (`uploads/forum-media/...`) sont **stockés en base et embarqués** dans le markdown des topics/commentaires, dans `ImagesJson` / URLs de blocs tuto, dans les entités `Message`, et dans `User.PdpPath`. Changer le schéma de chemin **casse toutes les références existantes** sans migration.
- `UploadReferenceScanner` (nettoyage des orphelins) **code en dur** le motif `uploads/(forum-media|lesson-media)/…`.
- `ModuleTransferService` (export/import) code en dur `uploads/lesson-media`.
- `FileUploadService.DeleteWithDerivativesAsync` et le garde-fou anti path-traversal sont bornés à `wwwroot/uploads` (la nouvelle arbo reste sous ce préfixe : OK).
- `StorageStatsService` agrège par dossier de type ; le hublot et la modération ([20](./20-moderation-messages-images-utilisateur.md)) agrègent les médias d'un user en re-scannant plusieurs dossiers.

## Comportement cible

Nouvelle arborescence, **un dossier par utilisateur, sous-découpé par source** :

```
uploads/
  users/
    {userId}/
      avatar/      → {userId}_pdp.webp (+ dérivés)
      forum/       → {guid}.<ext> (+ dérivés WebP)
      lesson/      → {guid}.<ext> (+ dérivés WebP)
      messages/    → {guid}.<ext>
```

- Regroupement par compte **tout en conservant la source** de chaque fichier (utile pour l'audit et pour distinguer un avatar d'une image de forum).
- Le hublot ([38](./38-storage-explorateur-fichiers.md)) affiche naturellement « un dossier = un utilisateur » ; ouvrir `users/{id}/` donne l'inventaire complet du compte.
- Tous les chemins restent **relatifs sous `wwwroot/uploads`** (servis en statique comme aujourd'hui, sauf l'avatar qui transite par l'endpoint blob par slug — inchangé côté contrat front).

## Étapes d'implémentation

### Back — câblage de l'`userId`

1. **Threader l'`userId`** dans les signatures d'upload : `ForumMediaUploadService`, `TutorialMediaUploadService`, `MessagingService` (photos) et `UserUploadService` reçoivent l'`userId` de l'auteur (déjà disponible dans le contexte authentifié des controllers appelants). L'avatar le connaît déjà.
2. **Centraliser le calcul du chemin** : une fabrique unique `UserUploadPaths` (ou méthode sur `IFileUploadService`) produit `uploads/users/{userId}/{category}` à partir de l'`userId` et d'une enum `UploadCategory { Avatar, Forum, Lesson, Messages }`. Plus aucune chaîne `uploads/forum-media` codée en dur dans les services.
3. **Adapter `UploadReferenceScanner`** : le motif doit matcher le nouveau schéma `uploads/users/{id}/(forum|lesson|messages)/…` (et, pendant la transition, **continuer à matcher l'ancien** `forum-media|lesson-media` pour ne pas casser le nettoyage des orphelins non encore migrés).
4. **Adapter `ModuleTransferService`** (export/import) : ne plus supposer `uploads/lesson-media`, dériver le dossier depuis l'auteur du module / la fabrique de chemins. Vérifier que l'import recolle les médias dans le dossier du bon utilisateur.
5. **Stats / hublot** : `StorageStatsService` agrège désormais par `users/{id}` ; exposer (option) une vue « poids par utilisateur » utile à l'audit. La modération ([20](./20-moderation-messages-images-utilisateur.md)) peut lister les médias d'un compte par simple parcours de `users/{id}/` au lieu de re-scanner 4 dossiers.

### Back — migration des données existantes

6. **Script de migration idempotent** (one-shot, exécutable via worker/commande admin) :
   - Pour chaque source, déterminer l'auteur : avatar via `User.PdpPath` (`userId` déjà dans le nom) ; messages via l'entité `Message` ; forum via le topic/commentaire propriétaire ; lesson via le module/leçon propriétaire.
   - **Déplacer** chaque fichier + ses dérivés WebP vers `uploads/users/{userId}/{category}/`.
   - **Réécrire les références stockées** : `User.PdpPath`, markdown topics/commentaires, `ImagesJson` / URLs blocs tuto, chemins des `Message`. Réécriture **transactionnelle par ressource**, basée sur `UploadReferenceScanner` pour retrouver les occurrences.
   - **Orphelins** : fichiers sans auteur identifiable → déplacés dans `uploads/users/_orphans/` (à trier manuellement, pas de suppression).
   - **Idempotence** : ré-exécuter le script ne doit rien casser (skip si déjà migré) ; journaliser un rapport (déplacés / réécrits / orphelins / erreurs).
7. **Compatibilité pendant la bascule** : tant que la migration n'est pas terminée, servir/résoudre les **deux schémas** (ancien et nouveau). Une fois la migration validée et le code déployé, l'ancien schéma ne reçoit plus d'écriture.

### Tests

8. Tests unitaires : fabrique de chemins (`users/{id}/{cat}`), `UploadReferenceScanner` (ancien + nouveau motif), réécriture de références (markdown, JSON, message, PdpPath), idempotence du script, anti path-traversal (l'`userId` injecté ne doit jamais permettre de sortir de `uploads`).
9. Test d'intégration migration : jeu de données mixte (avatar + forum + lesson + message + orphelin) → arbo finale conforme, références résolvables, ré-exécution sans effet.

## Points d'attention

- **Réécriture des références = point critique** : un chemin oublié = image cassée côté front. S'appuyer sur le scanner existant, couvrir markdown / HTML / URL absolue / JSON, et valider sur préprod avant prod.
- **Anti path-traversal** : l'`userId` doit être un identifiant validé (Guid/entier), jamais une valeur libre ; conserver le garde-fou « le chemin résolu reste sous `wwwroot/uploads` » de `FileUploadService`.
- **Attribution de l'auteur** : certains médias (forum/lesson) ne portent pas l'auteur dans le fichier — la migration doit remonter à la ressource propriétaire ; prévoir le cas non résolu (`_orphans/`).
- **RGPD / suppression de compte** : bénéfice secondaire — supprimer/exporter les données d'un user revient à traiter un seul dossier `users/{id}/`. À garder en tête pour une future feature « droit à l'effacement ».
- **Cohérence** : ne pas dupliquer la logique de chemin — une seule fabrique partagée par tous les services et par le script de migration.
- **Aucune régression contrat front** : les URLs servies restent sous `uploads/…` ; le srcset avatar slug-based ne change pas.

## Critères d'acceptation

- Tout nouvel upload (avatar, forum, lesson, message) atterrit sous `uploads/users/{userId}/{catégorie}/`.
- Le script de migration déplace les fichiers existants **et** réécrit toutes les références ; relancé, il est sans effet (idempotent) et produit un rapport.
- Après migration, aucune image cassée : avatars, images de forum/tuto et photos de messages s'affichent normalement.
- Dans le hublot, ouvrir `users/{id}/` montre l'intégralité des fichiers d'un compte, regroupés par source.
- Aucune chaîne de dossier d'upload n'est codée en dur hors de la fabrique de chemins ; `UploadReferenceScanner` et `ModuleTransferService` gèrent le nouveau schéma.
- Garde-fou anti path-traversal conservé et couvert par tests ; UI hublot sans émoji, i18n, accessible.
