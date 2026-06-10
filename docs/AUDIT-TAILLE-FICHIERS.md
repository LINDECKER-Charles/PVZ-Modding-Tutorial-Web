# Audit taille des fichiers — back & front

> Généré le 2026-06-10. Comptage en lignes brutes (`Get-Content`). Périmètre : `back-pvzf-modding/**/*.cs` (hors `bin/obj/Migrations`), `back-pvzf-modding.Tests/**/*.cs`, `front-pvzf-modding/src` + `scripts` (`.ts/.html/.css/.scss/.mjs`, hors `node_modules/dist`).

## Seuils retenus

| Type | OK | À surveiller | Trop gros (refacto) |
|---|---|---|---|
| C# (service/controller) | < 300 | 300–450 | > 450 |
| TS (composant/service) | < 300 | 300–450 | > 450 |
| HTML (template) | < 300 | 300–450 | > 450 |
| CSS (composant) | < 450 | 450–650 | > 650 |
| Specs (`*.spec.ts`, tests C#) | tolérance ×1,5 (un gros spec reflète la taille du sujet testé — il se réduit en découpant le sujet, pas le spec) |

---

## Fichiers trop gros — plan de refacto

### Backend

#### 1. `ModuleTransferService.cs` (1081 lignes) — priorité haute
4 responsabilités distinctes cohabitent. Découpage proposé, en gardant `IModuleTransferService` comme façade ou en exposant 3 interfaces dédiées :

| Nouvelle classe | Contenu extrait |
|---|---|
| `ModuleExportService` | `ExportAsync`, `BuildZip`, `ToBlockNode` |
| `ModuleImportService` | `PreviewAsync`, `ImportAsync`, `ImportMediaAsync`, `CopyMediaBytesAsync`, `UpsertModuleAsync`, `BuildLesson`, `BuildBlock`, `UniqueSlugAsync`, `BuildTranslationGroupMapAsync` |
| `ModuleTranslationService` | `TranslateModuleAsync`, `CloneModuleMediaAsync`, `CloneLessonEntity`, `CloneBlockEntity`, `RewriteMediaUrls`, `RewriteSingleUrl` |
| `ModuleArchiveCodec` (static/sans état) | `ReadArchiveAsync`, `ReadZip`, `DeserializeJson`, `EnsureCompatible`, `NormalizeLegacy`, `ValidatePayload`, `Parse*`, `MimeFor`, records `ParsedArchive`/`MediaEntry` |

Gain : le codec (parse + validation) devient testable sans DB ni mocks d'upload ; chaque flux (export/import/traduction) évolue indépendamment.

#### 2. `LessonService.cs` (906 lignes) — priorité haute
| Nouvelle classe | Contenu extrait |
|---|---|
| `LessonVersioningService` | `GetVersions`, `GetVersion`, `RestoreVersion`, `SnapshotLesson` |
| `LessonTranslationService` | `LinkTranslation`, `ListTranslations`, `GetLessonTranslations`, `FindLanguageConflictAsync` |
| `LessonBlockBuilder` (static, déjà pur) | `BuildBlocks`, `BuildImageBlock`, `FromBlockDto`, `ToBlockDto`, `BodyTextFromBlocks`, `ValidateLessonMeta`, `ValidateDifficulty`, `TrimToNull` |

`LessonService` conserve le CRUD + `GetBySlug` + `CreateDiscussion` (~350 lignes). Les méthodes du builder sont déjà `static` : extraction mécanique, zéro risque.

#### 3. `TopicService.cs` (813 lignes) — priorité haute
| Nouvelle classe | Contenu extrait |
|---|---|
| `TopicQueryService` | `List`, `ListHot`, `HotScore`, `HotCandidate`, `AggregateReactions`, `IncrementView` |
| `TopicControlService` | `Publish`, `Pin`, `Lock`, `AcceptAnswer`, `ToggleBookmark` (aligné sur `TopicControlRecords.cs` déjà séparé côté DTO) |
| `TopicTranslationService` | `LinkTranslation`, `GetTopicTranslations` |
| `TopicContentValidator` (static) | `ValidateContent`, `BuildSnippets` |

`TopicService` garde Create/Update/Delete/GetBySlug + helpers acteur (`CallerLanguage`, `CanMutate`).

#### 4. `MessagingService.cs` (549 lignes) — priorité moyenne
| Nouvelle classe | Contenu extrait |
|---|---|
| `MessageMediaService` | `SendImageMessage` (partie fichier), `ResolveMediaAsync` ×2, `ResolveFile`, `MediaUrl`, `RewriteSrcset`, `BaseUrl` |
| `MessagingProjections` (mapper) | `ToDto`, `TypeToken`, `ProjectConversation`, `Preview` |

#### 5. `AppDbContext.cs` (481 lignes) — priorité moyenne, refacto standard
Extraire le `OnModelCreating` en `IEntityTypeConfiguration<T>` par agrégat (`Infrastructure/Data/Configurations/{Users,Forum,Tutorial,Messaging,Payments}/…`) + `ApplyConfigurationsFromAssembly`. Le contexte retombe à ~80 lignes (DbSets + conventions).

#### 6. `StorageStatsService.cs` (491 lignes) — priorité basse
Au-dessus du seuil mais une seule responsabilité métier : séparer le scan filesystem (parcours `wwwroot`, classification) de l'agrégation/projection stats.

#### 7. À surveiller (pas d'action immédiate)
- `AdminModerationService.cs` (435) : cohérent, mais proche du seuil.
- `AdminController.cs` (361) : continuer le pattern déjà en place (`AdminStorageController`, `AdminStatsController`, `AdminLogsController`) — extraire les sous-ressources restantes (users, contenu) en contrôleurs dédiés.
- `Program.cs` (311) : extraire les blocs d'enregistrement DI en méthodes d'extension `ServiceCollectionExtensions` par couche.
- `TopicServiceTests.cs` (874, côté tests) : se découpera naturellement avec le split de `TopicService` (un fichier de tests par service extrait).

### Frontend

#### 1. `lesson-editor.ts` (1271 lignes) — priorité haute (god component)
Découpage en 4 axes :

| Extraction | Contenu |
|---|---|
| `lesson-block-mapper.ts` (fonctions pures) | `makeBlock`, `fromContentBlock`, `toContentBlock`, `toInput`, `collectImages`, `collectCompare`, `seedImages`, `makeImageRow`, `calloutSeed`, conversions difficulté |
| `BlockPaletteComponent` | `buildPaletteGroups`, `isFamilyOpen`, `toggleFamily`, `togglePaletteDrawer`, `insertPaletteItem*` (output `(insert)`) |
| `BlockImagesEditorComponent` | `addImageRow`, `removeImageRow`, `moveImage*`, `canAddImage`, `onImageUploaded`, `onCompareUploaded`, `imagePreview`, `comparePreview`, `trackImage` |
| `LessonEditorStore` (service signal-first) | état blocs + collapse + drag (`onCanvasDrop`, `onTailDrop`, `swap`, `moveUp/Down`, `announce*`), validation (`blocksValid`, `blockHasError`, `isEmptyBlock`) |

Le composant retombe à ~300 lignes (orchestration formulaire + panels lien/traduction). Le mapper pur se teste sans TestBed — c'est aussi le plus gros bloc du spec (927 lignes) qui se simplifie. Le template (599) et le CSS (735) suivent le découpage en sous-composants.

#### 2. `app.routes.ts` (510 lignes) — priorité haute, mécanique
Découper par domaine : `forum.routes.ts`, `tutorial.routes.ts`, `user.routes.ts`, `admin.routes.ts` + `loadChildren`. Bénéfice direct : lazy-loading par feature (bundle initial réduit) et fin du fichier-aimant à conflits git.

#### 3. `admin-user-detail` (615 ts + 630 html) — priorité haute
Template et classe portent plusieurs sections indépendantes. Extraire des sous-composants par section : `admin-user-profile-card`, `admin-user-sanctions`, `admin-user-uploads`, `admin-user-activity`. Chaque sous-composant prend l'entité en `input()` et émet les actions — le parent garde le chargement + dispatch.

#### 4. `comment-thread.ts` (561) — priorité moyenne
Extraire `CommentItemComponent` (affichage + édition inline + votes/réactions d'un commentaire) ; `comment-thread` ne garde que la liste, le tri et le formulaire de réponse. Réduit aussi le template (354) et le spec (457).

#### 5. `topic-list.ts` (540) — priorité moyenne
La synchronisation filtres ⇄ query-params est le gros morceau : extraire `TopicFiltersComponent` (UI) + un util pur `topic-query.ts` (sérialisation/désérialisation des params). Pattern réutilisable par `discovery`.

#### 6. `topic-editor.ts` (527) — priorité moyenne
Extraire la gestion snippets de code en sous-composant `code-snippets-editor` et mutualiser la validation markdown/upload avec ce qui existe (`markdown-editor`, `image-upload`).

#### 7. `messaging-store.service.ts` (507), `curriculum.ts` (471), `topic-detail.ts` (470) — priorité basse
- `messaging-store.service.ts` : taille acceptable pour un store signal-first ; si croissance, scinder presence/typing vs conversations/messages.
- `curriculum.ts` : extraire le regroupement/tri des modules en util pur `curriculum-grouping.ts`.
- `topic-detail.ts` : extraire le setup SEO/meta et le mapping réactions (le split de `comment-thread` en retire déjà une partie).

#### 8. À surveiller
- `module-editor.ts` (390), `messaging.component.ts` (401) : sous le seuil critique ; appliquer la même règle (mapper pur + sous-composants) au prochain passage dessus.
- CSS > 650 (`messaging` 932, `curriculum` 862, `home` 850, `topic-detail` 779, `lesson-editor` 735, `topic-editor` 702, `module-detail` 684, `comment-thread` 676, `friend-list` 672, `nav-bar` 658) : pas bloquant, mais factoriser les patterns répétés (cards, badges, toolbars) vers `styles/pvz-primitives.css` / `tokens.css` au lieu de les redéclarer par composant.

### Ordre d'exécution recommandé

1. Extractions **pures et mécaniques** (zéro risque, gros gain testabilité) : `LessonBlockBuilder`, `TopicContentValidator`, `ModuleArchiveCodec`, `lesson-block-mapper.ts`, `AppDbContext` → configurations.
2. **Découpage par flux** : `ModuleTransferService` → Export/Import/Translation ; `app.routes.ts` → routes par domaine.
3. **Sous-composants UI** : `lesson-editor`, `admin-user-detail`, `comment-thread`.
4. Le reste au fil de l'eau (règle scout : tout fichier touché au-dessus du seuil est découpé dans la même PR).

Chaque étape doit laisser les suites vertes (`test.cmd`) et la couverture ≥ 85 % (gate CI).

---

## Inventaire complet

<!-- INVENTAIRE -->
### Backend (211 fichiers)

| Lignes | Fichier | Statut |
|---:|---|---|
| 1081 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/ModuleTransferService.cs` | **TROP GROS** |
| 906 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/LessonService.cs` | **TROP GROS** |
| 813 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/TopicService.cs` | **TROP GROS** |
| 549 | `back-pvzf-modding/Infrastructure/Services/Application/Messaging/MessagingService.cs` | **TROP GROS** |
| 491 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/Storage/StorageStatsService.cs` | **TROP GROS** |
| 481 | `back-pvzf-modding/Infrastructure/Data/AppDbContext.cs` | **TROP GROS** |
| 435 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/AdminModerationService.cs` | à surveiller |
| 378 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/CommentService.cs` | à surveiller |
| 364 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/ModuleService.cs` | à surveiller |
| 361 | `back-pvzf-modding/API Layer/Controllers/Admin/AdminController.cs` | à surveiller |
| 343 | `back-pvzf-modding/Infrastructure/Services/Application/Payments/StripeService.cs` | à surveiller |
| 316 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/Storage/UploadMigrationService.cs` | à surveiller |
| 313 | `back-pvzf-modding/Infrastructure/Services/External/Upload/FileUploadService.cs` | à surveiller |
| 311 | `back-pvzf-modding/Infrastructure/Services/Application/Users/UserAccountService.cs` | à surveiller |
| 311 | `back-pvzf-modding/Program.cs` | à surveiller |
| 293 | `back-pvzf-modding/API Layer/Controllers/Users/UserController.cs` |  |
| 291 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/ReportService.cs` |  |
| 269 | `back-pvzf-modding/Infrastructure/Services/External/Logger/AuditLogReader.cs` |  |
| 262 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/Stats/AdminStatsService.cs` |  |
| 251 | `back-pvzf-modding/Infrastructure/Services/Application/Moderation/ModerationService.cs` |  |
| 239 | `back-pvzf-modding/Infrastructure/Services/Application/Friends/FriendService.cs` |  |
| 226 | `back-pvzf-modding/API Layer/Controllers/Admin/AdminStorageController.cs` |  |
| 225 | `back-pvzf-modding/Infrastructure/Services/External/Upload/ImageProcessingService.cs` |  |
| 210 | `back-pvzf-modding/Infrastructure/Services/Application/Support/ContactService.cs` |  |
| 207 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/CategoryService.cs` |  |
| 188 | `back-pvzf-modding/Infrastructure/Services/Application/Users/SlugService.cs` |  |
| 180 | `back-pvzf-modding/API Layer/Controllers/Users/MessagingController.cs` |  |
| 178 | `back-pvzf-modding/API Layer/Dtos/Tutorial/TutorialRecords.cs` |  |
| 177 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/AdminContentService.cs` |  |
| 167 | `back-pvzf-modding/Infrastructure/Services/External/Notification/NotificationService.cs` |  |
| 161 | `back-pvzf-modding/Infrastructure/Services/Application/Users/AuthService.cs` |  |
| 148 | `back-pvzf-modding/API Layer/Controllers/Forum/TopicController.cs` |  |
| 145 | `back-pvzf-modding/Infrastructure/Services/Application/Users/SecurityService.cs` |  |
| 142 | `back-pvzf-modding/API Layer/Controllers/Users/FriendController.cs` |  |
| 141 | `back-pvzf-modding/Infrastructure/Services/Application/Search/SearchService.cs` |  |
| 139 | `back-pvzf-modding/API Layer/Controllers/Tutorial/LessonController.cs` |  |
| 136 | `back-pvzf-modding/API Layer/Controllers/Payments/DonationController.cs` |  |
| 131 | `back-pvzf-modding/API Layer/Controllers/Tutorial/ModuleController.cs` |  |
| 131 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/TutorialContent.cs` |  |
| 124 | `back-pvzf-modding/Infrastructure/Services/External/Email/EmailFormateur.cs` |  |
| 118 | `back-pvzf-modding/API Layer/Dtos/Tutorial/ModuleExportRecords.cs` |  |
| 117 | `back-pvzf-modding/Domain/Entities/Users/User.cs` |  |
| 115 | `back-pvzf-modding/API Layer/Controllers/Users/AuthController.cs` |  |
| 115 | `back-pvzf-modding/Infrastructure/Services/Application/Users/IUserAccountService.cs` |  |
| 114 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/ReactionService.cs` |  |
| 109 | `back-pvzf-modding/API Layer/Dtos/Forum/ForumRecords.cs` |  |
| 102 | `back-pvzf-modding/Domain/Entities/Forum/Topic.cs` |  |
| 99 | `back-pvzf-modding/Infrastructure/Repositories/Users/UserRepository.cs` |  |
| 99 | `back-pvzf-modding/API Layer/Controllers/Moderation/ModerationController.cs` |  |
| 93 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/Logs/LogArchiveService.cs` |  |
| 93 | `back-pvzf-modding/API Layer/Dtos/Admin/StorageStatsRecords.cs` |  |
| 93 | `back-pvzf-modding/Infrastructure/Services/Application/I18n/LanguageResolver.cs` |  |
| 91 | `back-pvzf-modding/Infrastructure/Services/External/Upload/UserUploadPaths.cs` |  |
| 90 | `back-pvzf-modding/Domain/Entities/Tutorial/ContentBlock.cs` |  |
| 90 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/VoteService.cs` |  |
| 89 | `back-pvzf-modding/Domain/Factories/UserFactory.cs` |  |
| 88 | `back-pvzf-modding/API Layer/Controllers/Tutorial/ModuleTransferController.cs` |  |
| 87 | `back-pvzf-modding/Infrastructure/Services/Application/Messaging/PresenceService.cs` |  |
| 87 | `back-pvzf-modding/API Layer/Dtos/Admin/AdminModerationRecords.cs` |  |
| 84 | `back-pvzf-modding/API Layer/Controllers/Forum/ForumCategoryController.cs` |  |
| 83 | `back-pvzf-modding/Infrastructure/Services/External/Logger/FileAuditLogger.cs` |  |
| 82 | `back-pvzf-modding/API Layer/Errors/GlobalExceptionHandler.cs` |  |
| 81 | `back-pvzf-modding/API Layer/Controllers/Admin/AdminLogsController.cs` |  |
| 79 | `back-pvzf-modding/API Layer/Controllers/Forum/CommentController.cs` |  |
| 76 | `back-pvzf-modding/API Layer/Controllers/Admin/AdminAuditLogController.cs` |  |
| 76 | `back-pvzf-modding/API Layer/Controllers/Admin/AdminStatsController.cs` |  |
| 75 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/ProgressService.cs` |  |
| 75 | `back-pvzf-modding/API Layer/Hubs/NotificationHb.cs` |  |
| 74 | `back-pvzf-modding/Domain/Entities/Tutorial/Lesson.cs` |  |
| 74 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/VideoEmbedParser.cs` |  |
| 73 | `back-pvzf-modding/Infrastructure/Services/External/Upload/UserUploadService.cs` |  |
| 73 | `back-pvzf-modding/API Layer/Controllers/Users/NotificationController.cs` |  |
| 72 | `back-pvzf-modding/API Layer/Middleware/AuditLogMiddleware.cs` |  |
| 70 | `back-pvzf-modding/API Layer/Dtos/Users/UserRecord.cs` |  |
| 67 | `back-pvzf-modding/Infrastructure/Services/External/Email/EmailSender.cs` |  |
| 66 | `back-pvzf-modding/Infrastructure/Services/Application/Payments/DonationService.cs` |  |
| 66 | `back-pvzf-modding/API Layer/Dtos/Users/MessagingRecords.cs` |  |
| 65 | `back-pvzf-modding/Infrastructure/Services/Security/Auth/RefreshService.cs` |  |
| 63 | `back-pvzf-modding/API Layer/Dtos/Admin/AdminStatsRecords.cs` |  |
| 63 | `back-pvzf-modding/Domain/Entities/Users/Message.cs` |  |
| 61 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/Storage/IStorageStatsService.cs` |  |
| 60 | `back-pvzf-modding/Infrastructure/Services/External/Upload/MessageMediaPath.cs` |  |
| 60 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/LessonContentSerializer.cs` |  |
| 60 | `back-pvzf-modding/Infrastructure/Services/External/Upload/UploadReferenceScanner.cs` |  |
| 58 | `back-pvzf-modding/Domain/Authorization/Roles.cs` |  |
| 58 | `back-pvzf-modding/Infrastructure/Services/Security/Auth/JwtService.cs` |  |
| 57 | `back-pvzf-modding/Infrastructure/Services/Application/Messaging/IMessagingService.cs` |  |
| 56 | `back-pvzf-modding/API Layer/Controllers/Admin/AdminReportsController.cs` |  |
| 56 | `back-pvzf-modding/API Layer/Controllers/Tutorial/ProgressController.cs` |  |
| 55 | `back-pvzf-modding/Infrastructure/Services/Application/Seo/SeoInventoryService.cs` |  |
| 54 | `back-pvzf-modding/API Layer/Controllers/Users/SecurityController.cs` |  |
| 53 | `back-pvzf-modding/Infrastructure/Services/External/Logger/IAuditLogReader.cs` |  |
| 53 | `back-pvzf-modding/Domain/Entities/Support/ContactRequest.cs` |  |
| 53 | `back-pvzf-modding/Infrastructure/Services/External/Upload/IImageProcessingService.cs` |  |
| 52 | `back-pvzf-modding/API Layer/Controllers/Admin/AdminContactController.cs` |  |
| 52 | `back-pvzf-modding/Infrastructure/Services/Security/Auth/AuthCookieOptionsFactory.cs` |  |
| 51 | `back-pvzf-modding/Domain/Entities/Forum/Comment.cs` |  |
| 51 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/ILessonService.cs` |  |
| 51 | `back-pvzf-modding/Domain/Entities/Tutorial/Module.cs` |  |
| 50 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/AdminUserService.cs` |  |
| 50 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/IModuleTransferService.cs` |  |
| 49 | `back-pvzf-modding/Domain/Entities/Tutorial/TutorialEnums.cs` |  |
| 48 | `back-pvzf-modding/Infrastructure/Services/Security/Password/PasswordPolicy.cs` |  |
| 48 | `back-pvzf-modding/Infrastructure/Services/External/Worker/QueuedHostedService.cs` |  |
| 47 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/IModuleService.cs` |  |
| 47 | `back-pvzf-modding/Domain/Entities/Forum/Report.cs` |  |
| 46 | `back-pvzf-modding/Infrastructure/Services/Security/RateLimiting/RateLimitFilter.cs` |  |
| 46 | `back-pvzf-modding/Domain/Entities/Payments/Donation.cs` |  |
| 46 | `back-pvzf-modding/Domain/Entities/Forum/ForumEnums.cs` |  |
| 46 | `back-pvzf-modding/API Layer/Controllers/I18n/I18nController.cs` |  |
| 45 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/IAdminModerationService.cs` |  |
| 45 | `back-pvzf-modding/Infrastructure/Services/External/Upload/IFileUploadService.cs` |  |
| 45 | `back-pvzf-modding/Infrastructure/Services/Security/RateLimiting/RateLimiter.cs` |  |
| 45 | `back-pvzf-modding/Infrastructure/Services/Application/I18n/SupportedLanguages.cs` |  |
| 44 | `back-pvzf-modding/API Layer/Hubs/Core/PresenceTracker.cs` |  |
| 44 | `back-pvzf-modding/API Layer/Controllers/Forum/ForumMediaController.cs` |  |
| 42 | `back-pvzf-modding/Domain/Entities/Tutorial/LessonVersion.cs` |  |
| 41 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/ITopicService.cs` |  |
| 40 | `back-pvzf-modding/Infrastructure/Services/External/Logger/AsyncAuditLogger.cs` |  |
| 40 | `back-pvzf-modding/Infrastructure/Services/External/Upload/ForumMediaUploadService.cs` |  |
| 39 | `back-pvzf-modding/Infrastructure/Services/External/Upload/TutorialMediaUploadService.cs` |  |
| 39 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/IReportService.cs` |  |
| 37 | `back-pvzf-modding/API Layer/Controllers/Support/ContactController.cs` |  |
| 36 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/IAdminUserService.cs` |  |
| 36 | `back-pvzf-modding/API Layer/Dtos/Search/SearchRecords.cs` |  |
| 35 | `back-pvzf-modding/Domain/Entities/Users/Notification.cs` |  |
| 34 | `back-pvzf-modding/Infrastructure/Data/QueryablePagingExtensions.cs` |  |
| 34 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/Stats/IAdminStatsService.cs` |  |
| 34 | `back-pvzf-modding/Infrastructure/Services/External/Notification/INotificationService.cs` |  |
| 34 | `back-pvzf-modding/API Layer/Controllers/Forum/ReactionController.cs` |  |
| 34 | `back-pvzf-modding/Infrastructure/Services/External/Logger/AuditLogEntry.cs` |  |
| 33 | `back-pvzf-modding/Infrastructure/Services/Application/Users/ISecurityService.cs` |  |
| 33 | `back-pvzf-modding/API Layer/Controllers/Search/SearchController.cs` |  |
| 32 | `back-pvzf-modding/Infrastructure/Services/External/Worker/BackgroundTaskQueue.cs` |  |
| 31 | `back-pvzf-modding/API Layer/Dtos/Support/ContactRecords.cs` |  |
| 31 | `back-pvzf-modding/API Layer/Controllers/Seo/SeoController.cs` |  |
| 31 | `back-pvzf-modding/Infrastructure/Data/Converters/SnakeCaseLowerEnumConverter.cs` |  |
| 30 | `back-pvzf-modding/Infrastructure/Services/Application/I18n/ResolvedLanguageCultureProvider.cs` |  |
| 30 | `back-pvzf-modding/Domain/Entities/Users/Conversation.cs` |  |
| 29 | `back-pvzf-modding/API Layer/Dtos/ServiceRecord.cs` |  |
| 29 | `back-pvzf-modding/Infrastructure/Services/External/Upload/IUserUploadService.cs` |  |
| 29 | `back-pvzf-modding/API Layer/Dtos/Forum/ReportRecords.cs` |  |
| 28 | `back-pvzf-modding/Infrastructure/Services/Application/Users/IAuthService.cs` |  |
| 28 | `back-pvzf-modding/Domain/Entities/AuthTokens/ResetToken.cs` |  |
| 28 | `back-pvzf-modding/Infrastructure/Services/Application/Messaging/IPresenceService.cs` |  |
| 28 | `back-pvzf-modding/Domain/Entities/Forum/CodeSnippet.cs` |  |
| 28 | `back-pvzf-modding/Domain/Entities/AuthTokens/VerificationToken.cs` |  |
| 28 | `back-pvzf-modding/Domain/Entities/Forum/Vote.cs` |  |
| 28 | `back-pvzf-modding/Domain/Entities/Tutorial/LessonProgress.cs` |  |
| 27 | `back-pvzf-modding/Infrastructure/Services/Security/Token/TokenHasher.cs` |  |
| 26 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/IAdminContentService.cs` |  |
| 26 | `back-pvzf-modding/Domain/Entities/Forum/Reaction.cs` |  |
| 25 | `back-pvzf-modding/Domain/Factories/ResetTokenFactory.cs` |  |
| 25 | `back-pvzf-modding/Domain/Factories/VerificationTokenFactory.cs` |  |
| 25 | `back-pvzf-modding/API Layer/Dtos/Users/AuthRecord.cs` |  |
| 25 | `back-pvzf-modding/Infrastructure/Services/Security/Email/EmailNormalizer.cs` |  |
| 24 | `back-pvzf-modding/Infrastructure/Services/Application/Payments/IDonationService.cs` |  |
| 24 | `back-pvzf-modding/Domain/Entities/Forum/TopicBookmark.cs` |  |
| 23 | `back-pvzf-modding/API Layer/Hubs/Core/IPresenceTracker.cs` |  |
| 23 | `back-pvzf-modding/Infrastructure/Services/External/Notification/NotificationTypes.cs` |  |
| 23 | `back-pvzf-modding/Infrastructure/Services/Application/Tutorial/IProgressService.cs` |  |
| 22 | `back-pvzf-modding/Infrastructure/Services/External/Upload/IForumMediaUploadService.cs` |  |
| 22 | `back-pvzf-modding/Domain/Entities/AuthTokens/RefreshToken.cs` |  |
| 22 | `back-pvzf-modding/Infrastructure/Services/Application/I18n/ILanguageResolver.cs` |  |
| 22 | `back-pvzf-modding/Infrastructure/Services/Application/Support/IContactService.cs` |  |
| 22 | `back-pvzf-modding/Domain/Entities/Forum/Category.cs` |  |
| 21 | `back-pvzf-modding/Infrastructure/Services/External/Upload/ITutorialMediaUploadService.cs` |  |
| 21 | `back-pvzf-modding/API Layer/Dtos/Payments/DonationRecord.cs` |  |
| 21 | `back-pvzf-modding/Infrastructure/Services/Application/Moderation/IModerationService.cs` |  |
| 20 | `back-pvzf-modding/Domain/Entities/Forum/Tag.cs` |  |
| 20 | `back-pvzf-modding/Infrastructure/Repositories/Users/IUserRepository.cs` |  |
| 20 | `back-pvzf-modding/Infrastructure/Services/Application/Payments/IStripeService.cs` |  |
| 19 | `back-pvzf-modding/Infrastructure/Services/Application/Users/AuthResults.cs` |  |
| 19 | `back-pvzf-modding/API Layer/Dtos/Admin/AdminContentRecords.cs` |  |
| 19 | `back-pvzf-modding/Domain/Authorization/ClaimsPrincipalExtensions.cs` |  |
| 19 | `back-pvzf-modding/API Layer/Errors/ApiError.cs` |  |
| 19 | `back-pvzf-modding/Domain/Entities/Payments/ProcessedStripeEvent.cs` |  |
| 18 | `back-pvzf-modding/API Layer/Dtos/Tutorial/ModerationRecords.cs` |  |
| 18 | `back-pvzf-modding/Infrastructure/Services/Application/Friends/IFriendService.cs` |  |
| 18 | `back-pvzf-modding/Domain/Entities/Payments/DonationEnums.cs` |  |
| 18 | `back-pvzf-modding/Domain/Entities/Users/FriendRequest.cs` |  |
| 18 | `back-pvzf-modding/Infrastructure/Services/Security/Token/HexaToken.cs` |  |
| 17 | `back-pvzf-modding/Infrastructure/Services/Security/Auth/IRefreshService.cs` |  |
| 17 | `back-pvzf-modding/Infrastructure/Services/Security/RateLimiting/RateLimitAttribute.cs` |  |
| 17 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/Logs/ILogArchiveService.cs` |  |
| 17 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/ICategoryService.cs` |  |
| 17 | `back-pvzf-modding/API Layer/Dtos/Admin/UploadMigrationReport.cs` |  |
| 16 | `back-pvzf-modding/API Layer/Dtos/Forum/CategoryRecords.cs` |  |
| 16 | `back-pvzf-modding/API Layer/Dtos/Seo/SeoRecords.cs` |  |
| 16 | `back-pvzf-modding/API Layer/Dtos/Users/EmailRecord.cs` |  |
| 16 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/ICommentService.cs` |  |
| 16 | `back-pvzf-modding/Infrastructure/Services/Application/Admin/Storage/IUploadMigrationService.cs` |  |
| 15 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/IVoteService.cs` |  |
| 15 | `back-pvzf-modding/API Layer/Dtos/Users/NotificationDto.cs` |  |
| 14 | `back-pvzf-modding/Infrastructure/Services/Security/Auth/AuthCookieNames.cs` |  |
| 14 | `back-pvzf-modding/Infrastructure/Services/Application/Seo/ISeoInventoryService.cs` |  |
| 13 | `back-pvzf-modding/API Layer/Hubs/Core/CustomUserIdProvider.cs` |  |
| 13 | `back-pvzf-modding/Infrastructure/Services/External/Logger/IAuditLogger.cs` |  |
| 13 | `back-pvzf-modding/Infrastructure/Services/Application/Search/ISearchService.cs` |  |
| 13 | `back-pvzf-modding/Infrastructure/Services/Application/Users/ISlugService.cs` |  |
| 12 | `back-pvzf-modding/Infrastructure/Services/Application/Forum/IReactionService.cs` |  |
| 11 | `back-pvzf-modding/Domain/Entities/Forum/TopicTag.cs` |  |
| 9 | `back-pvzf-modding/Infrastructure/Services/External/Worker/IBackgroundTaskQueue.cs` |  |
| 9 | `back-pvzf-modding/API Layer/Dtos/PagedResult.cs` |  |
| 8 | `back-pvzf-modding/API Layer/Dtos/I18n/I18nRecords.cs` |  |
| 7 | `back-pvzf-modding/Infrastructure/Services/External/Logger/IAsyncAuditLogger.cs` |  |
| 7 | `back-pvzf-modding/API Layer/Dtos/Forum/TopicControlRecords.cs` |  |
| 7 | `back-pvzf-modding/Infrastructure/Services/External/Email/IMailSender.cs` |  |
| 7 | `back-pvzf-modding/Infrastructure/Services/Security/RateLimiting/IRateLimiter.cs` |  |
| 5 | `back-pvzf-modding/API Layer/Dtos/Moderation/ModerationRecords.cs` |  |
| 4 | `back-pvzf-modding/API Layer/Dtos/MessageRecord.cs` |  |

### Tests backend (104 fichiers)

| Lignes | Fichier | Statut |
|---:|---|---|
| 874 | `back-pvzf-modding.Tests/Forum/TopicServiceTests.cs` | **TROP GROS** |
| 596 | `back-pvzf-modding.Tests/Admin/StorageStatsServiceTests.cs` | à surveiller |
| 541 | `back-pvzf-modding.Tests/Tutorial/ModuleTransferServiceErrorTests.cs` | à surveiller |
| 501 | `back-pvzf-modding.Tests/Moderation/ModerationServiceTests.cs` | à surveiller |
| 445 | `back-pvzf-modding.Tests/Users/UserAccountServiceTests.cs` |  |
| 443 | `back-pvzf-modding.Tests/Tutorial/ModuleTransferServiceTests.cs` |  |
| 438 | `back-pvzf-modding.Tests/Messaging/MessagingServiceMediaTests.cs` |  |
| 422 | `back-pvzf-modding.Tests/Messaging/MessagingServiceTests.cs` |  |
| 418 | `back-pvzf-modding.Tests/Support/ContactServiceTests.cs` |  |
| 383 | `back-pvzf-modding.Tests/Notifications/NotificationServiceTests.cs` |  |
| 364 | `back-pvzf-modding.Tests/Admin/AdminStatsServiceTests.cs` |  |
| 339 | `back-pvzf-modding.Tests/Forum/CommentServiceTests.cs` |  |
| 320 | `back-pvzf-modding.Tests/Friends/FriendRequestServiceTests.cs` |  |
| 312 | `back-pvzf-modding.Tests/Controllers/Admin/AdminControllerTests.cs` |  |
| 279 | `back-pvzf-modding.Tests/Forum/ReportServiceTests.cs` |  |
| 275 | `back-pvzf-modding.Tests/Tutorial/LessonServiceCoverageTests.cs` |  |
| 270 | `back-pvzf-modding.Tests/Tutorial/LessonD4FeaturesTests.cs` |  |
| 265 | `back-pvzf-modding.Tests/Tutorial/ModuleServiceTests.cs` |  |
| 259 | `back-pvzf-modding.Tests/Upload/FileUploadServiceTests.cs` |  |
| 256 | `back-pvzf-modding.Tests/Seo/SeoInventoryServiceTests.cs` |  |
| 247 | `back-pvzf-modding.Tests/Users/AuthServiceTests.cs` |  |
| 237 | `back-pvzf-modding.Tests/Admin/AdminModerationServiceTests.cs` |  |
| 235 | `back-pvzf-modding.Tests/Users/UserRepositoryTests.cs` |  |
| 230 | `back-pvzf-modding.Tests/Controllers/Users/UserControllerTests.cs` |  |
| 229 | `back-pvzf-modding.Tests/Tutorial/LessonServiceTests.cs` |  |
| 226 | `back-pvzf-modding.Tests/Forum/CategoryServiceTests.cs` |  |
| 224 | `back-pvzf-modding.Tests/Upload/ImageProcessingServiceTests.cs` |  |
| 222 | `back-pvzf-modding.Tests/Controllers/Admin/AdminStorageControllerTests.cs` |  |
| 216 | `back-pvzf-modding.Tests/Forum/ForumTestBase.cs` |  |
| 215 | `back-pvzf-modding.Tests/Users/SecurityServiceTests.cs` |  |
| 207 | `back-pvzf-modding.Tests/Logger/AuditLogReaderTests.cs` |  |
| 206 | `back-pvzf-modding.Tests/Admin/LogArchiveServiceTests.cs` |  |
| 197 | `back-pvzf-modding.Tests/Users/SlugServiceTests.cs` |  |
| 196 | `back-pvzf-modding.Tests/Admin/UploadMigrationServiceTests.cs` |  |
| 192 | `back-pvzf-modding.Tests/Admin/AdminContentServiceTests.cs` |  |
| 173 | `back-pvzf-modding.Tests/Controllers/Admin/AdminStatsControllerTests.cs` |  |
| 168 | `back-pvzf-modding.Tests/Search/SearchServiceTests.cs` |  |
| 167 | `back-pvzf-modding.Tests/Controllers/Users/MessagingControllerTests.cs` |  |
| 156 | `back-pvzf-modding.Tests/Tutorial/ModuleServiceCoverageTests.cs` |  |
| 155 | `back-pvzf-modding.Tests/Messaging/PresenceServiceTests.cs` |  |
| 153 | `back-pvzf-modding.Tests/Domain/RolesTests.cs` |  |
| 150 | `back-pvzf-modding.Tests/Notifications/NotificationHubTests.cs` |  |
| 146 | `back-pvzf-modding.Tests/Payments/DonationServiceTests.cs` |  |
| 145 | `back-pvzf-modding.Tests/Controllers/Forum/TopicControllerTests.cs` |  |
| 143 | `back-pvzf-modding.Tests/Tutorial/TutorialTestBase.cs` |  |
| 141 | `back-pvzf-modding.Tests/Upload/MediaUploadServicesTests.cs` |  |
| 138 | `back-pvzf-modding.Tests/I18n/LanguageResolverTests.cs` |  |
| 136 | `back-pvzf-modding.Tests/Controllers/Tutorial/LessonControllerTests.cs` |  |
| 133 | `back-pvzf-modding.Tests/Search/SearchServiceDelegationTests.cs` |  |
| 131 | `back-pvzf-modding.Tests/Forum/ReactionServiceTests.cs` |  |
| 129 | `back-pvzf-modding.Tests/Controllers/Forum/CommentControllerTests.cs` |  |
| 127 | `back-pvzf-modding.Tests/Controllers/AuditLogMiddlewareTests.cs` |  |
| 127 | `back-pvzf-modding.Tests/Controllers/Payments/DonationControllerTests.cs` |  |
| 125 | `back-pvzf-modding.Tests/Security/JwtServiceTests.cs` |  |
| 125 | `back-pvzf-modding.Tests/Security/RateLimitFilterTests.cs` |  |
| 119 | `back-pvzf-modding.Tests/Controllers/Users/AuthControllerTests.cs` |  |
| 118 | `back-pvzf-modding.Tests/Payments/StripeServiceTests.cs` |  |
| 116 | `back-pvzf-modding.Tests/Controllers/Tutorial/ModuleControllerTests.cs` |  |
| 114 | `back-pvzf-modding.Tests/Tutorial/ProgressServiceTests.cs` |  |
| 111 | `back-pvzf-modding.Tests/Logger/FileAuditLoggerTests.cs` |  |
| 109 | `back-pvzf-modding.Tests/Forum/VoteServiceTests.cs` |  |
| 106 | `back-pvzf-modding.Tests/Data/QueryablePagingExtensionsTests.cs` |  |
| 105 | `back-pvzf-modding.Tests/Tutorial/TranslationServiceTests.cs` |  |
| 104 | `back-pvzf-modding.Tests/Controllers/Admin/AdminContactControllerTests.cs` |  |
| 102 | `back-pvzf-modding.Tests/Controllers/Users/FriendControllerTests.cs` |  |
| 102 | `back-pvzf-modding.Tests/Security/PasswordPolicyTests.cs` |  |
| 102 | `back-pvzf-modding.Tests/Admin/AdminUserServiceTests.cs` |  |
| 101 | `back-pvzf-modding.Tests/Tutorial/VideoEmbedParserTests.cs` |  |
| 98 | `back-pvzf-modding.Tests/Controllers/Forum/ForumCategoryControllerTests.cs` |  |
| 97 | `back-pvzf-modding.Tests/Domain/UserEntityTests.cs` |  |
| 93 | `back-pvzf-modding.Tests/Controllers/Tutorial/ProgressControllerTests.cs` |  |
| 89 | `back-pvzf-modding.Tests/Controllers/Tutorial/ModuleTransferControllerTests.cs` |  |
| 88 | `back-pvzf-modding.Tests/Security/TokenPrimitivesTests.cs` |  |
| 88 | `back-pvzf-modding.Tests/Controllers/Support/ContactControllerTests.cs` |  |
| 88 | `back-pvzf-modding.Tests/Security/RefreshServiceTests.cs` |  |
| 85 | `back-pvzf-modding.Tests/Controllers/Users/NotificationControllerTests.cs` |  |
| 78 | `back-pvzf-modding.Tests/Controllers/I18n/I18nControllerTests.cs` |  |
| 77 | `back-pvzf-modding.Tests/Controllers/GlobalExceptionHandlerTests.cs` |  |
| 77 | `back-pvzf-modding.Tests/Security/RateLimiterTests.cs` |  |
| 76 | `back-pvzf-modding.Tests/Worker/QueuedHostedServiceTests.cs` |  |
| 76 | `back-pvzf-modding.Tests/Domain/TokenFactoriesTests.cs` |  |
| 76 | `back-pvzf-modding.Tests/Controllers/Admin/AdminAuditLogControllerTests.cs` |  |
| 76 | `back-pvzf-modding.Tests/Notifications/PresenceTrackerTests.cs` |  |
| 75 | `back-pvzf-modding.Tests/Logger/AsyncAuditLoggerTests.cs` |  |
| 75 | `back-pvzf-modding.Tests/Controllers/Admin/AdminReportsControllerTests.cs` |  |
| 71 | `back-pvzf-modding.Tests/Controllers/Moderation/ModerationControllerTests.cs` |  |
| 71 | `back-pvzf-modding.Tests/Email/EmailFormateurTests.cs` |  |
| 70 | `back-pvzf-modding.Tests/Upload/UploadReferenceScannerTests.cs` |  |
| 69 | `back-pvzf-modding.Tests/Controllers/ControllerTestHelpers.cs` |  |
| 67 | `back-pvzf-modding.Tests/Controllers/Users/SecurityControllerTests.cs` |  |
| 65 | `back-pvzf-modding.Tests/I18n/SupportedLanguagesTests.cs` |  |
| 64 | `back-pvzf-modding.Tests/Controllers/Admin/AdminLogsControllerTests.cs` |  |
| 62 | `back-pvzf-modding.Tests/Controllers/Forum/ForumMediaControllerTests.cs` |  |
| 60 | `back-pvzf-modding.Tests/Controllers/Admin/StubAdminUserService.cs` |  |
| 58 | `back-pvzf-modding.Tests/Controllers/Forum/ReactionControllerTests.cs` |  |
| 54 | `back-pvzf-modding.Tests/Upload/UserUploadPathsTests.cs` |  |
| 52 | `back-pvzf-modding.Tests/Worker/BackgroundTaskQueueTests.cs` |  |
| 51 | `back-pvzf-modding.Tests/Controllers/Search/SearchControllerTests.cs` |  |
| 51 | `back-pvzf-modding.Tests/Domain/ClaimsPrincipalExtensionsTests.cs` |  |
| 47 | `back-pvzf-modding.Tests/Controllers/Seo/SeoControllerTests.cs` |  |
| 39 | `back-pvzf-modding.Tests/Security/EmailNormalizerTests.cs` |  |
| 34 | `back-pvzf-modding.Tests/Upload/MessageMediaPathTests.cs` |  |
| 29 | `back-pvzf-modding.Tests/Controllers/Forum/StubReportService.cs` |  |
| 27 | `back-pvzf-modding.Tests/Controllers/Tutorial/TutorialDetailFactory.cs` |  |

### Frontend (586 fichiers)

| Lignes | Fichier | Statut |
|---:|---|---|
| 1271 | `front-pvzf-modding/src/app/components/tutorial/lesson-editor/lesson-editor.ts` | **TROP GROS** |
| 932 | `front-pvzf-modding/src/app/components/user/messaging/messaging.component.css` | **TROP GROS** |
| 927 | `front-pvzf-modding/src/app/components/tutorial/lesson-editor/lesson-editor.spec.ts` | **TROP GROS** |
| 862 | `front-pvzf-modding/src/app/components/tutorial/curriculum/curriculum.css` | **TROP GROS** |
| 850 | `front-pvzf-modding/src/app/components/misc/home/home.component.css` | **TROP GROS** |
| 779 | `front-pvzf-modding/src/app/components/forum/topic-detail/topic-detail.css` | **TROP GROS** |
| 735 | `front-pvzf-modding/src/app/components/tutorial/lesson-editor/lesson-editor.css` | **TROP GROS** |
| 702 | `front-pvzf-modding/src/app/components/forum/topic-editor/topic-editor.css` | **TROP GROS** |
| 684 | `front-pvzf-modding/src/app/components/tutorial/module-detail/module-detail.css` | **TROP GROS** |
| 676 | `front-pvzf-modding/src/app/components/forum/topic-detail/comment-thread/comment-thread.css` | **TROP GROS** |
| 672 | `front-pvzf-modding/src/app/components/user/friend-list/friend-list.css` | **TROP GROS** |
| 658 | `front-pvzf-modding/src/app/components/misc/nav-bar/nav-bar.component.css` | **TROP GROS** |
| 630 | `front-pvzf-modding/src/app/components/admin/user/admin-user-detail/admin-user-detail.html` | **TROP GROS** |
| 618 | `front-pvzf-modding/src/app/components/user/profil/profil.component.css` | à surveiller |
| 615 | `front-pvzf-modding/src/app/components/admin/user/admin-user-detail/admin-user-detail.ts` | **TROP GROS** |
| 599 | `front-pvzf-modding/src/app/components/tutorial/lesson-editor/lesson-editor.html` | **TROP GROS** |
| 564 | `front-pvzf-modding/src/app/components/admin/user/admin-user-detail/admin-user-detail.spec.ts` | à surveiller |
| 562 | `front-pvzf-modding/src/app/components/forum/topic-list/topic-list.css` | à surveiller |
| 561 | `front-pvzf-modding/src/app/components/forum/topic-detail/comment-thread/comment-thread.ts` | **TROP GROS** |
| 540 | `front-pvzf-modding/src/app/components/forum/topic-list/topic-list.ts` | **TROP GROS** |
| 527 | `front-pvzf-modding/src/app/components/forum/topic-editor/topic-editor.ts` | **TROP GROS** |
| 516 | `front-pvzf-modding/src/styles/admin-theme.css` | à surveiller |
| 511 | `front-pvzf-modding/src/app/components/search/discovery/discovery.css` | à surveiller |
| 510 | `front-pvzf-modding/src/app/app.routes.ts` | **TROP GROS** |
| 507 | `front-pvzf-modding/src/app/services/user/messaging-store.service.ts` | **TROP GROS** |
| 496 | `front-pvzf-modding/src/styles/action.css` | à surveiller |
| 471 | `front-pvzf-modding/src/app/components/tutorial/curriculum/curriculum.ts` | **TROP GROS** |
| 470 | `front-pvzf-modding/src/app/components/forum/topic-detail/topic-detail.ts` | **TROP GROS** |
| 457 | `front-pvzf-modding/src/app/components/forum/topic-detail/comment-thread/comment-thread.spec.ts` | à surveiller |
| 436 | `front-pvzf-modding/src/styles/pvz-editor.css` |  |
| 424 | `front-pvzf-modding/src/app/components/forum/topic-editor/topic-editor.spec.ts` |  |
| 420 | `front-pvzf-modding/src/styles/input.css` |  |
| 413 | `front-pvzf-modding/src/app/components/admin/user/admin-user-detail/admin-user-detail.css` |  |
| 401 | `front-pvzf-modding/src/app/components/user/messaging/messaging.component.ts` | à surveiller |
| 397 | `front-pvzf-modding/src/app/components/tutorial/curriculum/curriculum.html` | à surveiller |
| 397 | `front-pvzf-modding/src/app/components/user/notifications/notifications-list.css` |  |
| 396 | `front-pvzf-modding/src/app/components/tutorial/module-detail/module-detail.html` | à surveiller |
| 390 | `front-pvzf-modding/src/app/components/tutorial/module-editor/module-editor.ts` | à surveiller |
| 385 | `front-pvzf-modding/src/app/components/forum/topic-editor/topic-editor.html` | à surveiller |
| 382 | `front-pvzf-modding/src/app/components/tutorial/lesson-detail/lesson-detail.css` |  |
| 376 | `front-pvzf-modding/src/app/components/user/messaging/messaging.component.html` | à surveiller |
| 373 | `front-pvzf-modding/scripts/audit-token-contrast.mjs` | à surveiller |
| 369 | `front-pvzf-modding/src/app/components/user/messaging/messaging.component.spec.ts` |  |
| 365 | `front-pvzf-modding/src/app/components/tutorial/curriculum/curriculum.spec.ts` |  |
| 363 | `front-pvzf-modding/src/app/components/tutorial/module-editor/module-editor.css` |  |
| 362 | `front-pvzf-modding/src/app/components/forum/topic-list/topic-list.spec.ts` |  |
| 360 | `front-pvzf-modding/src/styles/tokens.css` |  |
| 354 | `front-pvzf-modding/src/app/components/forum/topic-detail/comment-thread/comment-thread.html` | à surveiller |
| 350 | `front-pvzf-modding/src/app/services/user/messaging-store.service.spec.ts` |  |
| 346 | `front-pvzf-modding/src/app/components/forum/topic-detail/topic-detail.spec.ts` |  |
| 343 | `front-pvzf-modding/src/app/services/meta/content-seo.service.ts` | à surveiller |
| 327 | `front-pvzf-modding/src/app/services/request/admin/admin-request.ts` | à surveiller |
| 326 | `front-pvzf-modding/src/styles/pvz-primitives.css` |  |
| 319 | `front-pvzf-modding/src/app/components/user/profil/profil.component.html` | à surveiller |
| 319 | `front-pvzf-modding/src/app/components/admin/storage-stats/storage-explorer/storage-explorer.ts` | à surveiller |
| 317 | `front-pvzf-modding/src/app/components/tutorial/lesson-detail/lesson-detail.ts` | à surveiller |
| 316 | `front-pvzf-modding/src/app/models/tutorial/tutorial.model.ts` | à surveiller |
| 316 | `front-pvzf-modding/src/app/components/user/notifications/notifications-list.ts` | à surveiller |
| 312 | `front-pvzf-modding/src/app/services/meta/sitemap.service.ts` | à surveiller |
| 312 | `front-pvzf-modding/src/app/components/misc/nav-bar/nav-bar.component.html` | à surveiller |
| 311 | `front-pvzf-modding/src/app/components/forum/topic-detail/topic-detail.html` | à surveiller |
| 307 | `front-pvzf-modding/src/app/components/admin/analytics/admin-analytics.ts` | à surveiller |
| 304 | `front-pvzf-modding/src/styles/markdown.css` |  |
| 295 | `front-pvzf-modding/src/app/components/tutorial/module-editor/module-editor.spec.ts` |  |
| 288 | `front-pvzf-modding/src/app/components/admin/storage-stats/storage-explorer/storage-explorer.css` |  |
| 287 | `front-pvzf-modding/src/fonts.css` |  |
| 286 | `front-pvzf-modding/src/app/components/tutorial/module-detail/module-detail.ts` |  |
| 284 | `front-pvzf-modding/src/app/components/user/friend-list/friend-list.html` |  |
| 283 | `front-pvzf-modding/src/app/components/forum/topic-card/topic-card.css` |  |
| 273 | `front-pvzf-modding/src/app/components/admin/storage-stats/storage-stats.css` |  |
| 271 | `front-pvzf-modding/src/app/components/user/public-profile/public-profile.component.css` |  |
| 270 | `front-pvzf-modding/src/server.ts` |  |
| 270 | `front-pvzf-modding/src/app/services/meta/content-seo.service.spec.ts` |  |
| 269 | `front-pvzf-modding/src/app/components/shared/markdown-editor/markdown-editor.ts` |  |
| 269 | `front-pvzf-modding/src/app/services/request/api-endpoints.ts` |  |
| 266 | `front-pvzf-modding/src/app/directives/reveal.directive.spec.ts` |  |
| 261 | `front-pvzf-modding/src/app/components/search/discovery/discovery.ts` |  |
| 260 | `front-pvzf-modding/src/app/components/tutorial/lesson-detail/lesson-detail.spec.ts` |  |
| 258 | `front-pvzf-modding/src/app/components/admin/dev-test/lang-detection-test/lang-detection-test.css` |  |
| 256 | `front-pvzf-modding/src/app/components/admin/reports/admin-reports.ts` |  |
| 255 | `front-pvzf-modding/src/app/components/tutorial/module-detail/module-detail.spec.ts` |  |
| 248 | `front-pvzf-modding/src/app/components/forum/topic-list/topic-list.html` |  |
| 248 | `front-pvzf-modding/src/app/components/shared/markdown-editor/markdown-editor.css` |  |
| 244 | `front-pvzf-modding/src/app/components/user/notification-bell/notification-bell.component.css` |  |
| 244 | `front-pvzf-modding/src/app/models/forum/forum.model.ts` |  |
| 243 | `front-pvzf-modding/src/app/components/admin/analytics/admin-analytics.html` |  |
| 243 | `front-pvzf-modding/src/app/components/admin/admin-nav/admin-nav.css` |  |
| 242 | `front-pvzf-modding/src/app/components/tutorial/module-import/module-import.css` |  |
| 242 | `front-pvzf-modding/src/app/services/request/auth.service.ts` |  |
| 238 | `front-pvzf-modding/src/app/components/misc/home/home.component.html` |  |
| 237 | `front-pvzf-modding/src/app/services/request/admin/admin-request.spec.ts` |  |
| 232 | `front-pvzf-modding/src/app/components/admin/audit-logs/admin-audit-logs.html` |  |
| 227 | `front-pvzf-modding/src/app/components/admin/storage-stats/storage-stats.html` |  |
| 225 | `front-pvzf-modding/src/app/components/misc/footer/footer.component.css` |  |
| 225 | `front-pvzf-modding/src/app/components/admin/reports/admin-reports.spec.ts` |  |
| 224 | `front-pvzf-modding/scripts/generate-image-derivatives.mjs` |  |
| 224 | `front-pvzf-modding/src/app/directives/reveal.directive.ts` |  |
| 220 | `front-pvzf-modding/src/app/components/shared/image-upload/image-upload.ts` |  |
| 218 | `front-pvzf-modding/src/app/services/core/language.ts` |  |
| 216 | `front-pvzf-modding/src/app/components/search/discovery/discovery.spec.ts` |  |
| 212 | `front-pvzf-modding/src/app/components/admin/moderation/admin-moderation.css` |  |
| 212 | `front-pvzf-modding/src/app/services/request/auth.service.spec.ts` |  |
| 212 | `front-pvzf-modding/src/app/components/admin/storage-stats/storage-stats.ts` |  |
| 212 | `front-pvzf-modding/src/app/components/tutorial/lesson-version-history/lesson-version-history.ts` |  |
| 210 | `front-pvzf-modding/src/app/components/user/friend-list/friend-list.spec.ts` |  |
| 209 | `front-pvzf-modding/src/app/services/meta/sitemap.service.spec.ts` |  |
| 208 | `front-pvzf-modding/src/app/components/search/discovery/discovery.html` |  |
| 203 | `front-pvzf-modding/src/app/components/admin/storage-stats/storage-explorer/storage-explorer.spec.ts` |  |
| 203 | `front-pvzf-modding/src/app/components/tutorial/lesson-detail/lesson-detail.html` |  |
| 202 | `front-pvzf-modding/src/app/components/user/notifications/notifications-list.spec.ts` |  |
| 202 | `front-pvzf-modding/src/app/components/admin/analytics/admin-analytics.spec.ts` |  |
| 199 | `front-pvzf-modding/src/app/components/user/public-profile/public-profile.component.ts` |  |
| 199 | `front-pvzf-modding/src/app/components/tutorial/lesson-version-history/lesson-version-history.css` |  |
| 195 | `front-pvzf-modding/src/app/components/user/profil/profil.component.spec.ts` |  |
| 194 | `front-pvzf-modding/src/app/components/misc/nav-bar/nav-bar.component.spec.ts` |  |
| 193 | `front-pvzf-modding/src/app/components/admin/reports/admin-reports.html` |  |
| 191 | `front-pvzf-modding/src/app/components/admin/storage-stats/storage-explorer/storage-explorer.html` |  |
| 190 | `front-pvzf-modding/src/app/services/request/forum/topic.service.spec.ts` |  |
| 189 | `front-pvzf-modding/src/app/services/core/language.spec.ts` |  |
| 189 | `front-pvzf-modding/src/app/components/tutorial/translation-source-modal/translation-source-modal.ts` |  |
| 186 | `front-pvzf-modding/src/app/components/shared/media-gallery/media-gallery.css` |  |
| 185 | `front-pvzf-modding/src/app/components/shared/image-upload/image-upload.spec.ts` |  |
| 183 | `front-pvzf-modding/src/app/components/admin/charts/chart-math.ts` |  |
| 182 | `front-pvzf-modding/src/app/components/admin/audit-logs/admin-audit-logs.ts` |  |
| 181 | `front-pvzf-modding/src/app/services/meta/meta.service.spec.ts` |  |
| 180 | `front-pvzf-modding/src/app/components/admin/reports/admin-reports.css` |  |
| 177 | `front-pvzf-modding/src/app/components/admin/admin-nav/admin-nav.html` |  |
| 176 | `front-pvzf-modding/src/app/components/tutorial/block-library/block-library.css` |  |
| 176 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/admin-dashboard.ts` |  |
| 176 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/admin-dashboard.html` |  |
| 174 | `front-pvzf-modding/src/app/components/user/friend-list/friend-list.ts` |  |
| 174 | `front-pvzf-modding/src/app/components/misc/home/home.component.ts` |  |
| 173 | `front-pvzf-modding/src/app/services/forum/markdown.service.ts` |  |
| 170 | `front-pvzf-modding/src/app/components/tutorial/module-editor/module-editor.html` |  |
| 170 | `front-pvzf-modding/src/app/components/shared/callout/callout.css` |  |
| 169 | `front-pvzf-modding/src/app/components/admin/action/admin-users/admin-users.ts` |  |
| 168 | `front-pvzf-modding/src/app/services/request/tutorial/lesson.service.spec.ts` |  |
| 168 | `front-pvzf-modding/src/app/components/admin/contact/admin-contact.ts` |  |
| 168 | `front-pvzf-modding/src/app/components/admin/contact/admin-contact.html` |  |
| 168 | `front-pvzf-modding/src/app/components/admin/dev-test/lang-detection-test/lang-detection-test.html` |  |
| 167 | `front-pvzf-modding/src/app/components/shared/avatar/avatar.component.ts` |  |
| 166 | `front-pvzf-modding/src/app/components/misc/nav-menu/nav-menu.component.css` |  |
| 165 | `front-pvzf-modding/src/app/components/shared/image-upload/image-upload.css` |  |
| 165 | `front-pvzf-modding/src/app/services/user/notification-store.service.spec.ts` |  |
| 165 | `front-pvzf-modding/src/app/components/payment/donation-history/donation-history.component.css` |  |
| 163 | `front-pvzf-modding/src/app/components/misc/contact/contact.component.spec.ts` |  |
| 162 | `front-pvzf-modding/src/app/components/admin/contact/admin-contact.spec.ts` |  |
| 161 | `front-pvzf-modding/src/app/core/interceptors/auth-interceptor.spec.ts` |  |
| 160 | `front-pvzf-modding/src/app/services/meta/meta.service.ts` |  |
| 160 | `front-pvzf-modding/src/app/components/user/public-profile/public-profile.component.html` |  |
| 159 | `front-pvzf-modding/src/app/components/user/notifications/notifications-list.html` |  |
| 158 | `front-pvzf-modding/src/app/components/admin/action/admin-users/admin-users.html` |  |
| 156 | `front-pvzf-modding/src/app/services/toaster/toast-container.component.css` |  |
| 156 | `front-pvzf-modding/src/app/components/misc/nav-bar/nav-bar.component.ts` |  |
| 156 | `front-pvzf-modding/src/app/components/admin/contact/admin-contact.css` |  |
| 155 | `front-pvzf-modding/src/app/components/admin/audit-logs/admin-audit-logs.css` |  |
| 154 | `front-pvzf-modding/src/app/components/shared/pagination/pagination.spec.ts` |  |
| 153 | `front-pvzf-modding/src/app/services/request/user/user-request.service.spec.ts` |  |
| 151 | `front-pvzf-modding/src/app/components/forum/topic-card/topic-card.html` |  |
| 150 | `front-pvzf-modding/src/app/app.ts` |  |
| 150 | `front-pvzf-modding/src/app/components/tutorial/lesson-version-history/lesson-version-history.spec.ts` |  |
| 150 | `front-pvzf-modding/src/app/components/tutorial/module-import/module-import.spec.ts` |  |
| 149 | `front-pvzf-modding/src/app/services/user/notification-store.service.ts` |  |
| 147 | `front-pvzf-modding/src/app/components/user/profil/profil.component.ts` |  |
| 147 | `front-pvzf-modding/src/app/components/shared/moderation-modal/moderation-modal.css` |  |
| 146 | `front-pvzf-modding/src/app/components/tutorial/module-import/module-import.ts` |  |
| 145 | `front-pvzf-modding/src/app/components/tutorial/module-import/module-import.html` |  |
| 145 | `front-pvzf-modding/src/app/components/shared/moderation-modal/moderation-modal.ts` |  |
| 145 | `front-pvzf-modding/src/app/components/admin/action/admin-users/admin-users.spec.ts` |  |
| 144 | `front-pvzf-modding/src/app/components/misc/contact/contact.component.ts` |  |
| 144 | `front-pvzf-modding/src/app/components/shared/page-head/page-head.css` |  |
| 144 | `front-pvzf-modding/src/app/components/tutorial/translation-source-modal/translation-source-modal.css` |  |
| 143 | `front-pvzf-modding/src/app/models/tutorial/callout-catalog.ts` |  |
| 140 | `front-pvzf-modding/src/app/components/admin/audit-logs/admin-audit-logs.spec.ts` |  |
| 139 | `front-pvzf-modding/src/app/components/tutorial/lesson-version-history/lesson-version-history.html` |  |
| 138 | `front-pvzf-modding/src/app/components/misc/contact/contact.component.html` |  |
| 137 | `front-pvzf-modding/src/app/components/shared/checkbox/checkbox.component.css` |  |
| 136 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/admin-dashboard.css` |  |
| 136 | `front-pvzf-modding/src/app/models/user/message.model.ts` |  |
| 135 | `front-pvzf-modding/src/app/components/admin/moderation/admin-moderation.html` |  |
| 134 | `front-pvzf-modding/src/app/components/admin/storage-stats/storage-stats.spec.ts` |  |
| 133 | `front-pvzf-modding/src/app/services/request/abstract-request.service.ts` |  |
| 131 | `front-pvzf-modding/src/app/components/shared/callout/callout.spec.ts` |  |
| 131 | `front-pvzf-modding/src/app/app.spec.ts` |  |
| 130 | `front-pvzf-modding/src/app/components/admin/charts/chart-math.spec.ts` |  |
| 128 | `front-pvzf-modding/src/app/components/forum/topic-card/topic-card.spec.ts` |  |
| 126 | `front-pvzf-modding/src/app/components/forum/topic-detail/reaction-bar/reaction-bar.css` |  |
| 124 | `front-pvzf-modding/src/app/components/shared/code-block/code-block.css` |  |
| 124 | `front-pvzf-modding/src/app/components/admin/charts/group-bars/group-bars.ts` |  |
| 123 | `front-pvzf-modding/src/app/services/request/forum/topic.service.ts` |  |
| 123 | `front-pvzf-modding/src/app/components/shared/markdown-editor/markdown-editor.html` |  |
| 123 | `front-pvzf-modding/src/app/components/forum/topic-detail/reaction-bar/reaction-bar.ts` |  |
| 122 | `front-pvzf-modding/src/app/models/user/notification.model.ts` |  |
| 122 | `front-pvzf-modding/src/app/components/user/profil/delete-account/delete-account.component.html` |  |
| 122 | `front-pvzf-modding/src/app/components/auth/register/register.component.html` |  |
| 121 | `front-pvzf-modding/src/app/components/shared/translation-switcher/translation-switcher.ts` |  |
| 119 | `front-pvzf-modding/src/app/components/payment/donation/donation.component.html` |  |
| 119 | `front-pvzf-modding/src/app/components/user/public-profile/public-profile.component.spec.ts` |  |
| 117 | `front-pvzf-modding/src/app/services/request/tutorial/lesson.service.ts` |  |
| 117 | `front-pvzf-modding/src/app/components/payment/donation/donation.component.spec.ts` |  |
| 116 | `front-pvzf-modding/src/app/components/admin/action/admin-users/admin-users.css` |  |
| 115 | `front-pvzf-modding/src/app/services/request/tutorial/module-transfer.service.ts` |  |
| 114 | `front-pvzf-modding/src/app/components/shared/author-link/author-link.ts` |  |
| 113 | `front-pvzf-modding/src/app/components/shared/media-compare/media-compare.css` |  |
| 112 | `front-pvzf-modding/src/app/services/user/notification-signalr.service.ts` |  |
| 112 | `front-pvzf-modding/src/app/components/admin/dev-test/lang-detection-test/lang-detection-test.ts` |  |
| 112 | `front-pvzf-modding/src/app/components/shared/translation-switcher/translation-switcher.css` |  |
| 112 | `front-pvzf-modding/src/app/services/core/filter-prefs.service.ts` |  |
| 112 | `front-pvzf-modding/src/app/components/user/notification-bell/notification-bell.component.spec.ts` |  |
| 112 | `front-pvzf-modding/src/app/components/payment/donation-history/donation-history.component.spec.ts` |  |
| 111 | `front-pvzf-modding/src/app/components/payment/donation/donation.component.css` |  |
| 111 | `front-pvzf-modding/src/app/components/shared/sun-picker/sun-picker.spec.ts` |  |
| 109 | `front-pvzf-modding/src/app/components/auth/reset-password/reset-password.component.spec.ts` |  |
| 108 | `front-pvzf-modding/src/app/components/shared/moderation-modal/moderation-modal.spec.ts` |  |
| 108 | `front-pvzf-modding/src/app/components/misc/footer/footer.component.html` |  |
| 108 | `front-pvzf-modding/src/app/components/shared/code-block/code-block.spec.ts` |  |
| 108 | `front-pvzf-modding/src/app/components/shared/callout/callout.ts` |  |
| 108 | `front-pvzf-modding/src/app/components/user/profil/edit-slug/edit-slug.component.spec.ts` |  |
| 108 | `front-pvzf-modding/src/app/components/payment/donation/donation.component.ts` |  |
| 107 | `front-pvzf-modding/src/app/components/user/notification-bell/notification-bell.component.ts` |  |
| 107 | `front-pvzf-modding/src/app/components/tutorial/translation-source-modal/translation-source-modal.spec.ts` |  |
| 106 | `front-pvzf-modding/src/app/components/shared/markdown-editor/markdown-editor.spec.ts` |  |
| 106 | `front-pvzf-modding/src/app/components/payment/donation-history/donation-history.component.html` |  |
| 105 | `front-pvzf-modding/src/app/components/shared/translation-switcher/translation-switcher.spec.ts` |  |
| 105 | `front-pvzf-modding/src/app/components/misc/home/hero-elem/hero-elem.ts` |  |
| 103 | `front-pvzf-modding/src/app/components/admin/charts/donut/donut.css` |  |
| 103 | `front-pvzf-modding/src/app/components/user/profil/edit-email/edit-email.component.ts` |  |
| 103 | `front-pvzf-modding/src/app/components/shared/icon/icon.component.ts` |  |
| 102 | `front-pvzf-modding/src/app/components/forum/topic-card/topic-card.ts` |  |
| 102 | `front-pvzf-modding/src/app/services/request/moderation/moderation.service.spec.ts` |  |
| 102 | `front-pvzf-modding/src/app/models/admin/admin-moderation.model.ts` |  |
| 101 | `front-pvzf-modding/src/app/components/shared/image-upload/image-upload.html` |  |
| 101 | `front-pvzf-modding/src/app/services/request/user/messaging.service.spec.ts` |  |
| 101 | `front-pvzf-modding/src/app/components/admin/charts/donut/donut.ts` |  |
| 101 | `front-pvzf-modding/src/app/services/request/tutorial/module.service.ts` |  |
| 100 | `front-pvzf-modding/src/app/services/utils/lesson-gating.spec.ts` |  |
| 100 | `front-pvzf-modding/scripts/check-i18n.mjs` |  |
| 100 | `front-pvzf-modding/src/app/services/request/tutorial/module.service.spec.ts` |  |
| 100 | `front-pvzf-modding/src/styles/title.css` |  |
| 99 | `front-pvzf-modding/src/app/services/request/forum/forum-media.service.ts` |  |
| 99 | `front-pvzf-modding/src/app/guards/role-guard.factory.spec.ts` |  |
| 99 | `front-pvzf-modding/src/styles/base.css` |  |
| 97 | `front-pvzf-modding/src/app/components/shared/form-action/form-action.component.spec.ts` |  |
| 97 | `front-pvzf-modding/src/app/services/request/user/messaging.service.ts` |  |
| 96 | `front-pvzf-modding/src/app/components/user/profil/edit-slug/edit-slug.component.ts` |  |
| 95 | `front-pvzf-modding/src/app/components/shared/checkbox/checkbox.component.ts` |  |
| 94 | `front-pvzf-modding/src/app/services/request/user/friend-request.spec.ts` |  |
| 93 | `front-pvzf-modding/src/app/components/auth/verify-email/verify-email.component.spec.ts` |  |
| 92 | `front-pvzf-modding/src/app/components/payment/donation-history/donation-history.component.ts` |  |
| 92 | `front-pvzf-modding/src/app/services/request/moderation/moderation.service.ts` |  |
| 92 | `front-pvzf-modding/src/app/components/shared/media-gallery/media-gallery.ts` |  |
| 91 | `front-pvzf-modding/src/app/components/shared/error-state/error-state.css` |  |
| 91 | `front-pvzf-modding/src/app/services/request/user/security-request.service.spec.ts` |  |
| 90 | `front-pvzf-modding/src/app/components/admin/charts/line-chart/line-chart.ts` |  |
| 90 | `front-pvzf-modding/src/app/components/auth/forgot-password/forgot-password.component.spec.ts` |  |
| 90 | `front-pvzf-modding/src/app/components/shared/video-embed/video-url.spec.ts` |  |
| 90 | `front-pvzf-modding/src/app/components/auth/confirm-email/confirm-email.component.ts` |  |
| 89 | `front-pvzf-modding/src/app/components/admin/all-users/all-users.component.html` |  |
| 89 | `front-pvzf-modding/src/app/components/auth/reset-password/reset-password.component.html` |  |
| 88 | `front-pvzf-modding/src/app/components/admin/analytics/admin-analytics.css` |  |
| 88 | `front-pvzf-modding/src/app/components/shared/media-gallery/media-gallery.spec.ts` |  |
| 88 | `front-pvzf-modding/src/app/components/user/profil/edit-password/edit-password.component.html` |  |
| 88 | `front-pvzf-modding/src/app/components/shared/media-gallery/media-gallery.html` |  |
| 87 | `front-pvzf-modding/src/app/services/request/tutorial/progress.service.spec.ts` |  |
| 87 | `front-pvzf-modding/src/app/components/user/messaging-bell/messaging-bell.component.css` |  |
| 86 | `front-pvzf-modding/src/app/components/admin/charts/donut/donut.spec.ts` |  |
| 86 | `front-pvzf-modding/src/app/components/auth/confirm-email/confirm-email.component.spec.ts` |  |
| 86 | `front-pvzf-modding/src/app/components/admin/all-users/all-users.component.css` |  |
| 85 | `front-pvzf-modding/src/app/components/user/profil/delete-account/delete-account.component.ts` |  |
| 85 | `front-pvzf-modding/src/app/components/shared/code-block/code-block.ts` |  |
| 85 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/admin-dashboard.spec.ts` |  |
| 84 | `front-pvzf-modding/src/app/services/forms/form-state.ts` |  |
| 84 | `front-pvzf-modding/src/app/components/shared/pagination/pagination.ts` |  |
| 84 | `front-pvzf-modding/src/app/components/user/profil/toggle-visibility/toggle-visibility.component.spec.ts` |  |
| 83 | `front-pvzf-modding/src/app/components/admin/dev-test/lang-detection-test/lang-detection-test.spec.ts` |  |
| 81 | `front-pvzf-modding/src/styles/code.css` |  |
| 81 | `front-pvzf-modding/src/app/components/shared/password-input/password-input.component.ts` |  |
| 80 | `front-pvzf-modding/src/app/components/misc/home/cta-register-login/cta-register-login.css` |  |
| 80 | `front-pvzf-modding/scripts/codemod-picture-pvzf.mjs` |  |
| 80 | `front-pvzf-modding/src/app/components/shared/avatar/avatar.component.spec.ts` |  |
| 79 | `front-pvzf-modding/src/app/components/shared/sun-rating/sun-rating.spec.ts` |  |
| 79 | `front-pvzf-modding/src/app/components/tutorial/translation-source-modal/translation-source-modal.html` |  |
| 79 | `front-pvzf-modding/src/app/components/admin/charts/line-chart/line-chart.spec.ts` |  |
| 79 | `front-pvzf-modding/src/app/services/request/tutorial/module-transfer.service.spec.ts` |  |
| 78 | `front-pvzf-modding/src/app/components/shared/checkbox/checkbox.component.spec.ts` |  |
| 78 | `front-pvzf-modding/src/app/services/forms/form-state.spec.ts` |  |
| 78 | `front-pvzf-modding/src/app/components/shared/pagination/pagination.css` |  |
| 78 | `front-pvzf-modding/src/app/models/admin/admin-stats.model.ts` |  |
| 77 | `front-pvzf-modding/src/app/services/request/user/user-request.service.ts` |  |
| 77 | `front-pvzf-modding/src/app/components/misc/nav-menu/nav-menu.component.ts` |  |
| 75 | `front-pvzf-modding/src/app/components/shared/empty-state/empty-state.spec.ts` |  |
| 75 | `front-pvzf-modding/src/app/components/shared/video-embed/video-url.ts` |  |
| 75 | `front-pvzf-modding/src/app/components/admin/charts/bars-h/bars-h.spec.ts` |  |
| 75 | `front-pvzf-modding/src/app/services/toaster/toast.service.spec.ts` |  |
| 74 | `front-pvzf-modding/src/app/components/user/profil/toggle-visibility/toggle-visibility.component.ts` |  |
| 73 | `front-pvzf-modding/src/app/components/admin/charts/group-bars/group-bars.spec.ts` |  |
| 73 | `front-pvzf-modding/src/app/components/shared/skeleton/skeleton.css` |  |
| 73 | `front-pvzf-modding/src/app/guards/lang.guard.spec.ts` |  |
| 73 | `front-pvzf-modding/src/app/components/admin/charts/bars-h/bars-h.ts` |  |
| 72 | `front-pvzf-modding/src/app/components/forum/topic-detail/reaction-bar/reaction-bar.spec.ts` |  |
| 72 | `front-pvzf-modding/src/app/services/forum/markdown.service.spec.ts` |  |
| 72 | `front-pvzf-modding/src/app/components/auth/forgot-password/forgot-password.component.ts` |  |
| 71 | `front-pvzf-modding/src/app/components/shared/video-embed/video-embed.ts` |  |
| 71 | `front-pvzf-modding/src/app/components/admin/logs-download/logs-download.css` |  |
| 71 | `front-pvzf-modding/src/app/services/request/tutorial/progress.service.ts` |  |
| 71 | `front-pvzf-modding/src/app/services/utils/validation.service.ts` |  |
| 71 | `front-pvzf-modding/src/app/services/request/forum/forum-media.service.spec.ts` |  |
| 71 | `front-pvzf-modding/src/app/components/shared/sun-picker/sun-picker.css` |  |
| 70 | `front-pvzf-modding/src/app/models/admin/storage-stats.model.ts` |  |
| 69 | `front-pvzf-modding/src/app/components/user/notification-bell/notification-bell.component.html` |  |
| 69 | `front-pvzf-modding/src/app/guards/no-auth.guard.spec.ts` |  |
| 69 | `front-pvzf-modding/src/app/components/misc/nav-menu/nav-menu.component.spec.ts` |  |
| 69 | `front-pvzf-modding/src/app/components/admin/logs-download/logs-download.ts` |  |
| 69 | `front-pvzf-modding/src/styles/layout.css` |  |
| 69 | `front-pvzf-modding/src/app/components/auth/reset-password/reset-password.component.ts` |  |
| 69 | `front-pvzf-modding/src/app/services/core/filter-prefs.service.spec.ts` |  |
| 69 | `front-pvzf-modding/src/app/components/admin/logs-download/logs-download.spec.ts` |  |
| 69 | `front-pvzf-modding/scripts/check-no-smart-quotes.mjs` |  |
| 68 | `front-pvzf-modding/src/app/services/utils/lesson-gating.ts` |  |
| 68 | `front-pvzf-modding/src/app/components/shared/block-renderer/block-renderer.spec.ts` |  |
| 68 | `front-pvzf-modding/src/app/components/admin/charts/bars-h/bars-h.css` |  |
| 68 | `front-pvzf-modding/src/app/components/shared/password-input/password-input.component.spec.ts` |  |
| 68 | `front-pvzf-modding/src/app/core/interceptors/auth-interceptor.ts` |  |
| 68 | `front-pvzf-modding/src/app/components/shared/prog-bar/prog-bar.spec.ts` |  |
| 68 | `front-pvzf-modding/src/app/components/shared/supporter-badge/supporter-badge.component.css` |  |
| 67 | `front-pvzf-modding/src/app/components/admin/charts/sparkline/sparkline.ts` |  |
| 67 | `front-pvzf-modding/src/app/components/user/profil/edit-password/edit-password.component.ts` |  |
| 67 | `front-pvzf-modding/src/app/components/shared/supporter-badge/supporter-badge.component.spec.ts` |  |
| 66 | `front-pvzf-modding/src/app/components/admin/admin-layout/admin-layout.ts` |  |
| 65 | `front-pvzf-modding/src/app/pipes/notification-text.pipe.spec.ts` |  |
| 65 | `front-pvzf-modding/src/app/components/shared/media-compare/media-compare.ts` |  |
| 65 | `front-pvzf-modding/src/app/components/admin/charts/group-bars/group-bars.css` |  |
| 65 | `front-pvzf-modding/src/app/models/i18n/i18n.model.ts` |  |
| 64 | `front-pvzf-modding/src/app/services/core/theme.ts` |  |
| 64 | `front-pvzf-modding/src/app/pipes/loc-link.pipe.spec.ts` |  |
| 63 | `front-pvzf-modding/src/styles/menu.css` |  |
| 63 | `front-pvzf-modding/src/app/components/shared/empty-state/empty-state.css` |  |
| 63 | `front-pvzf-modding/src/app/components/shared/moderation-modal/moderation-modal.html` |  |
| 63 | `front-pvzf-modding/src/app/components/user/profil/edit-slug/edit-slug.component.html` |  |
| 63 | `front-pvzf-modding/src/app/services/toaster/toast-container.component.spec.ts` |  |
| 63 | `front-pvzf-modding/src/app/components/auth/forgot-password/forgot-password.component.html` |  |
| 62 | `front-pvzf-modding/src/app/components/shared/sun-picker/sun-picker.ts` |  |
| 62 | `front-pvzf-modding/src/app/components/shared/media-compare/media-compare.spec.ts` |  |
| 62 | `front-pvzf-modding/src/testing/message.mock.ts` |  |
| 62 | `front-pvzf-modding/src/app/pipes/loc-link.pipe.ts` |  |
| 62 | `front-pvzf-modding/src/app/components/admin/charts/chart.types.ts` |  |
| 62 | `front-pvzf-modding/src/app/components/misc/legal/legal-page/legal-page.component.css` |  |
| 62 | `front-pvzf-modding/src/styles/utils.css` |  |
| 61 | `front-pvzf-modding/src/app/components/misc/home/hero-elem/hero-elem.css` |  |
| 61 | `front-pvzf-modding/src/app/components/misc/language-switcher/language-switcher.component.css` |  |
| 61 | `front-pvzf-modding/src/app/services/request/forum/comment.service.spec.ts` |  |
| 61 | `front-pvzf-modding/src/app/components/shared/skeleton/skeleton-lines.spec.ts` |  |
| 60 | `front-pvzf-modding/src/app/core/i18n/translate-server.loader.ts` |  |
| 60 | `front-pvzf-modding/src/app/components/admin/admin-layout/admin-layout.css` |  |
| 60 | `front-pvzf-modding/src/app/components/auth/register/register.component.ts` |  |
| 60 | `front-pvzf-modding/src/app/components/user/profil/edit-email/edit-email.component.html` |  |
| 60 | `front-pvzf-modding/src/app/components/shared/icon/icon.component.spec.ts` |  |
| 59 | `front-pvzf-modding/src/app/services/request/payment/donation.service.spec.ts` |  |
| 59 | `front-pvzf-modding/src/app/services/request/forum/forum-category.service.spec.ts` |  |
| 59 | `front-pvzf-modding/src/app/models/moderation/moderation.model.ts` |  |
| 58 | `front-pvzf-modding/src/app/services/toaster/toast.service.ts` |  |
| 58 | `front-pvzf-modding/src/testing/test-setup.ts` |  |
| 58 | `front-pvzf-modding/src/app/app.routes.server.ts` |  |
| 58 | `front-pvzf-modding/src/app/components/admin/moderation/admin-moderation.ts` |  |
| 58 | `front-pvzf-modding/src/app/guards/role-guard.factory.ts` |  |
| 57 | `front-pvzf-modding/src/app/services/request/user/notification.service.spec.ts` |  |
| 57 | `front-pvzf-modding/src/app/components/shared/error-state/error-state.spec.ts` |  |
| 57 | `front-pvzf-modding/src/app/components/admin/admin-nav/admin-nav.ts` |  |
| 57 | `front-pvzf-modding/src/app/components/misc/language-switcher/language-switcher.component.spec.ts` |  |
| 57 | `front-pvzf-modding/src/app/components/auth/login/login.component.html` |  |
| 57 | `front-pvzf-modding/src/app/components/auth/verify-email/verify-email.component.ts` |  |
| 56 | `front-pvzf-modding/src/app/components/shared/markdown-editor/markdown-editor.zoneless.spec.ts` |  |
| 55 | `front-pvzf-modding/src/app/components/shared/role-badge/role-badge.component.spec.ts` |  |
| 55 | `front-pvzf-modding/src/app/components/admin/charts/sparkline/sparkline.spec.ts` |  |
| 55 | `front-pvzf-modding/src/app/components/shared/block-renderer/block-renderer.ts` |  |
| 54 | `front-pvzf-modding/src/app/components/shared/media-image/media-image.spec.ts` |  |
| 54 | `front-pvzf-modding/src/app/pipes/notification-text.pipe.ts` |  |
| 54 | `front-pvzf-modding/src/app/models/user/user.model.ts` |  |
| 54 | `front-pvzf-modding/src/app/components/shared/video-embed/video-embed.spec.ts` |  |
| 53 | `front-pvzf-modding/src/app/components/user/profil/toggle-visibility/toggle-visibility.component.html` |  |
| 53 | `front-pvzf-modding/src/app/components/shared/role-badge/role-badge.component.ts` |  |
| 53 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/components/admin-panel/admin-panel.spec.ts` |  |
| 52 | `front-pvzf-modding/src/app/components/shared/page-head/page-head.spec.ts` |  |
| 52 | `front-pvzf-modding/src/app/services/user/notification-signalr.service.spec.ts` |  |
| 51 | `front-pvzf-modding/src/app/components/shared/form-action/form-action.component.ts` |  |
| 51 | `front-pvzf-modding/src/app/components/tutorial/block-library/block-library.html` |  |
| 51 | `front-pvzf-modding/src/app/services/utils/avatar-url.ts` |  |
| 51 | `front-pvzf-modding/src/app/components/shared/callout/callout.html` |  |
| 50 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/components/admin-kpi-card/admin-kpi-card.spec.ts` |  |
| 50 | `front-pvzf-modding/src/app/services/request/forum/comment.service.ts` |  |
| 49 | `front-pvzf-modding/src/app/components/misc/legal/privacy-policy/privacy-policy.component.spec.ts` |  |
| 49 | `front-pvzf-modding/src/app/components/shared/supporter-badge/supporter-badge.component.ts` |  |
| 49 | `front-pvzf-modding/src/app/components/misc/contact/contact.component.css` |  |
| 49 | `front-pvzf-modding/src/app/components/misc/legal/legal-page/legal-page.component.ts` |  |
| 49 | `front-pvzf-modding/src/app/services/request/support/contact.service.ts` |  |
| 49 | `front-pvzf-modding/src/app/models/user/roles.ts` |  |
| 49 | `front-pvzf-modding/src/app/guards/lang.guard.ts` |  |
| 48 | `front-pvzf-modding/src/app/guards/is-moderator.guard.spec.ts` |  |
| 48 | `front-pvzf-modding/src/app/guards/is-moddeur.guard.spec.ts` |  |
| 48 | `front-pvzf-modding/src/app/components/shared/block-renderer/block-renderer.html` |  |
| 47 | `front-pvzf-modding/src/app/services/request/search/search.service.spec.ts` |  |
| 47 | `front-pvzf-modding/src/app/components/admin/charts/group-bars/group-bars.html` |  |
| 47 | `front-pvzf-modding/src/app/components/auth/login/login.component.ts` |  |
| 47 | `front-pvzf-modding/src/app/components/misc/legal/legal-notice/legal-notice.component.spec.ts` |  |
| 46 | `front-pvzf-modding/src/app/components/admin/all-users/all-users.component.ts` |  |
| 46 | `front-pvzf-modding/src/app/components/shared/responsive-image/responsive-image.ts` |  |
| 46 | `front-pvzf-modding/src/app/components/auth/confirm-email/confirm-email.component.html` |  |
| 46 | `front-pvzf-modding/src/app/components/shared/media-image/media-image.ts` |  |
| 46 | `front-pvzf-modding/src/app/services/utils/avatar-url.spec.ts` |  |
| 46 | `front-pvzf-modding/src/app/components/misc/about/about.component.css` |  |
| 46 | `front-pvzf-modding/src/app/components/misc/footer/footer.component.spec.ts` |  |
| 46 | `front-pvzf-modding/src/app/components/misc/about/about.component.html` |  |
| 45 | `front-pvzf-modding/src/app/app.config.ts` |  |
| 45 | `front-pvzf-modding/src/app/components/shared/checkbox/checkbox.component.html` |  |
| 45 | `front-pvzf-modding/src/app/components/admin/admin.routes.ts` |  |
| 45 | `front-pvzf-modding/src/app/services/request/user/friend-request.ts` |  |
| 45 | `front-pvzf-modding/src/app/components/admin/charts/donut/donut.html` |  |
| 45 | `front-pvzf-modding/src/styles/card.css` |  |
| 45 | `front-pvzf-modding/src/app/components/admin/logs-download/logs-download.html` |  |
| 44 | `front-pvzf-modding/src/app/components/admin/charts/line-chart/line-chart.css` |  |
| 44 | `front-pvzf-modding/src/app/components/shared/pagination/pagination.html` |  |
| 43 | `front-pvzf-modding/src/app/components/shared/translation-switcher/translation-switcher.html` |  |
| 43 | `front-pvzf-modding/src/app/models/admin/admin-user.model.ts` |  |
| 43 | `front-pvzf-modding/src/app/services/request/user/security-request.service.ts` |  |
| 43 | `front-pvzf-modding/src/app/components/user/profil/edit-name/edit-name.component.html` |  |
| 43 | `front-pvzf-modding/src/app/components/user/profil/edit-name/edit-name.component.ts` |  |
| 43 | `front-pvzf-modding/src/app/components/auth/verify-email/verify-email.component.html` |  |
| 43 | `front-pvzf-modding/src/app/components/shared/responsive-image/responsive-image.spec.ts` |  |
| 42 | `front-pvzf-modding/src/custom-theme.scss` |  |
| 42 | `front-pvzf-modding/src/app/components/shared/role-badge/role-badge.component.css` |  |
| 42 | `front-pvzf-modding/src/app/services/request/i18n/i18n.service.spec.ts` |  |
| 42 | `front-pvzf-modding/src/app/services/request/user/notification.service.ts` |  |
| 42 | `front-pvzf-modding/src/app/components/shared/video-embed/video-embed.css` |  |
| 41 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/components/admin-kpi-card/admin-kpi-card.ts` |  |
| 41 | `front-pvzf-modding/src/app/components/user/messaging-bell/messaging-bell.component.spec.ts` |  |
| 41 | `front-pvzf-modding/src/app/components/misc/legal/terms/terms.component.spec.ts` |  |
| 40 | `front-pvzf-modding/src/app/components/admin/dev-test/dev-test.css` |  |
| 40 | `front-pvzf-modding/src/app/components/misc/legal/privacy-policy/privacy-policy.component.ts` |  |
| 39 | `front-pvzf-modding/src/styles/moderation.css` |  |
| 39 | `front-pvzf-modding/src/app/core/api-error.ts` |  |
| 39 | `front-pvzf-modding/src/app/components/user/profil/toggle-visibility/toggle-visibility.component.css` |  |
| 39 | `front-pvzf-modding/src/app/components/tutorial/block-library/block-library.ts` |  |
| 38 | `front-pvzf-modding/src/app/components/misc/legal/terms/terms.component.ts` |  |
| 38 | `front-pvzf-modding/src/app/services/toaster/toast-container.component.ts` |  |
| 38 | `front-pvzf-modding/src/app/components/shared/prog-bar/prog-bar.css` |  |
| 37 | `front-pvzf-modding/src/styles/link.css` |  |
| 37 | `front-pvzf-modding/src/app/components/shared/fusion-sep/fusion-sep.css` |  |
| 37 | `front-pvzf-modding/src/app/components/shared/password-input/password-input.component.html` |  |
| 37 | `front-pvzf-modding/src/app/services/request/forum/forum-category.service.ts` |  |
| 37 | `front-pvzf-modding/src/app/components/misc/legal/legal-notice/legal-notice.component.ts` |  |
| 37 | `front-pvzf-modding/src/styles.css` |  |
| 37 | `front-pvzf-modding/src/app/components/forum/topic-detail/reaction-bar/reaction-bar.html` |  |
| 36 | `front-pvzf-modding/src/app/components/tutorial/block-library/block-library.spec.ts` |  |
| 36 | `front-pvzf-modding/src/app/services/request/payment/donation.service.ts` |  |
| 36 | `front-pvzf-modding/src/app/components/misc/language-switcher/language-switcher.component.ts` |  |
| 35 | `front-pvzf-modding/src/app/services/request/i18n/i18n.service.ts` |  |
| 35 | `front-pvzf-modding/src/app/components/shared/fusion-sep/fusion-sep.spec.ts` |  |
| 34 | `front-pvzf-modding/src/index.html` |  |
| 34 | `front-pvzf-modding/src/app/components/shared/skeleton/skeleton-lines.ts` |  |
| 34 | `front-pvzf-modding/src/app/components/shared/form-action/form-action.component.html` |  |
| 34 | `front-pvzf-modding/src/app/models/payment/donation.model.ts` |  |
| 34 | `front-pvzf-modding/src/app/components/shared/empty-state/empty-state.ts` |  |
| 34 | `front-pvzf-modding/src/app/components/shared/skeleton/skeleton-card.spec.ts` |  |
| 33 | `front-pvzf-modding/src/app/components/shared/code-block/code-block.html` |  |
| 33 | `front-pvzf-modding/src/app/components/admin/dev-test/dev-test.spec.ts` |  |
| 33 | `front-pvzf-modding/src/app/components/shared/media-image/media-image.css` |  |
| 33 | `front-pvzf-modding/src/app/services/request/search/search.service.ts` |  |
| 32 | `front-pvzf-modding/src/app/directives/password-strength.directive.spec.ts` |  |
| 32 | `front-pvzf-modding/src/app/config/donation.config.ts` |  |
| 31 | `front-pvzf-modding/src/app/components/admin/charts/chart-tones.css` |  |
| 31 | `front-pvzf-modding/src/app/components/user/messaging-bell/messaging-bell.component.ts` |  |
| 31 | `front-pvzf-modding/src/app/models/support/contact.model.ts` |  |
| 31 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/components/admin-panel/admin-panel.ts` |  |
| 31 | `front-pvzf-modding/src/app/components/shared/sun-picker/sun-picker.html` |  |
| 30 | `front-pvzf-modding/src/app/pipe/truncate-pip.spec.ts` |  |
| 29 | `front-pvzf-modding/src/app/components/shared/media-compare/media-compare.html` |  |
| 29 | `front-pvzf-modding/src/app/components/shared/responsive-image/responsive-image.html` |  |
| 29 | `front-pvzf-modding/src/app/models/audit/audit-log.model.ts` |  |
| 29 | `front-pvzf-modding/src/app/components/shared/sun-rating/sun-rating.ts` |  |
| 29 | `front-pvzf-modding/src/app/services/request/forum/reaction.service.spec.ts` |  |
| 28 | `front-pvzf-modding/src/app/directives/password-strength.directive.ts` |  |
| 28 | `front-pvzf-modding/src/app/services/toaster/toast-container.component.html` |  |
| 27 | `front-pvzf-modding/src/app/components/admin/admin-layout/admin-layout.html` |  |
| 27 | `front-pvzf-modding/src/app/services/utils/display-service.ts` |  |
| 27 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/components/admin-panel/admin-panel.html` |  |
| 27 | `front-pvzf-modding/src/app/components/admin/charts/sparkline/sparkline.css` |  |
| 27 | `front-pvzf-modding/src/app/components/misc/legal/legal-page/legal-page.component.html` |  |
| 27 | `front-pvzf-modding/src/app/guards/no-auth.guard.ts` |  |
| 27 | `front-pvzf-modding/src/app/models/search/search.model.ts` |  |
| 26 | `front-pvzf-modding/src/app/components/shared/error-state/error-state.html` |  |
| 26 | `front-pvzf-modding/src/app/services/utils/sprite-derivatives.ts` |  |
| 26 | `front-pvzf-modding/src/app/components/shared/prog-bar/prog-bar.ts` |  |
| 26 | `front-pvzf-modding/src/app/components/admin/charts/line-chart/line-chart.html` |  |
| 25 | `front-pvzf-modding/src/app/components/admin/all-users/all-users.component.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/shared/page-head/page-head.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/admin/admin-layout/admin-layout.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/admin/admin-nav/admin-nav.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/user/profil/delete-account/delete-account.component.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/misc/home/home.component.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/misc/home/cta-register-login/cta-register-login.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/admin/moderation/admin-moderation.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/misc/about/about.component.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/auth/register/register.component.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/user/profil/edit-email/edit-email.component.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/user/profil/edit-name/edit-name.component.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/auth/login/login.component.spec.ts` |  |
| 25 | `front-pvzf-modding/src/app/components/user/profil/edit-password/edit-password.component.spec.ts` |  |
| 24 | `front-pvzf-modding/src/app/components/shared/error-state/error-state.ts` |  |
| 24 | `front-pvzf-modding/src/app/components/misc/home/hero-elem/hero-elem.spec.ts` |  |
| 24 | `front-pvzf-modding/src/app/components/shared/empty-state/empty-state.html` |  |
| 23 | `front-pvzf-modding/src/app/components/misc/nav-menu/nav-menu.component.html` |  |
| 23 | `front-pvzf-modding/src/app/models/user/friend.model.ts` |  |
| 22 | `front-pvzf-modding/src/app/components/payment/donation-cancel/donation-cancel.component.spec.ts` |  |
| 22 | `front-pvzf-modding/src/app/components/payment/donation-success/donation-success.component.spec.ts` |  |
| 22 | `front-pvzf-modding/src/app/services/utils/sprite-derivatives.spec.ts` |  |
| 22 | `front-pvzf-modding/src/app/components/misc/lang-shell/lang-shell.component.spec.ts` |  |
| 21 | `front-pvzf-modding/src/app/components/shared/sun-rating/sun-rating.css` |  |
| 21 | `front-pvzf-modding/src/app/components/shared/page-head/page-head.html` |  |
| 21 | `front-pvzf-modding/src/app/components/misc/home/cta-register-login/cta-register-login.html` |  |
| 20 | `front-pvzf-modding/src/app/components/admin/dev-test/dev-test.ts` |  |
| 20 | `front-pvzf-modding/src/app/app.html` |  |
| 20 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/components/admin-kpi-card/admin-kpi-card.html` |  |
| 20 | `front-pvzf-modding/src/app/components/misc/footer/footer.component.ts` |  |
| 20 | `front-pvzf-modding/src/app/components/shared/video-embed/video-embed.html` |  |
| 20 | `front-pvzf-modding/src/app/models/admin/admin-user-content.model.ts` |  |
| 19 | `front-pvzf-modding/src/app/services/request/abstract-request.service.spec.ts` |  |
| 19 | `front-pvzf-modding/src/app/app.css` |  |
| 19 | `front-pvzf-modding/src/app/components/shared/sun-rating/sun-rating.html` |  |
| 19 | `front-pvzf-modding/src/app/components/shared/fusion-sep/fusion-sep.ts` |  |
| 19 | `front-pvzf-modding/src/app/components/misc/language-switcher/language-switcher.component.html` |  |
| 18 | `front-pvzf-modding/src/app/components/admin/dev-test/dev-test.html` |  |
| 18 | `front-pvzf-modding/src/app/components/shared/media-image/media-image.html` |  |
| 18 | `front-pvzf-modding/src/app/site.config.ts` |  |
| 18 | `front-pvzf-modding/src/app/components/misc/about/about.component.ts` |  |
| 17 | `front-pvzf-modding/src/app/app.config.server.ts` |  |
| 17 | `front-pvzf-modding/src/app/components/user/messaging-bell/messaging-bell.component.html` |  |
| 17 | `front-pvzf-modding/src/app/guards/auth.guard.spec.ts` |  |
| 17 | `front-pvzf-modding/src/app/guards/is-admin.guard.spec.ts` |  |
| 16 | `front-pvzf-modding/src/app/components/payment/donation-cancel/donation-cancel.component.html` |  |
| 16 | `front-pvzf-modding/src/app/services/request/forum/reaction.service.ts` |  |
| 16 | `front-pvzf-modding/src/app/components/shared/supporter-badge/supporter-badge.component.html` |  |
| 16 | `front-pvzf-modding/src/app/services/core/theme.spec.ts` |  |
| 16 | `front-pvzf-modding/src/app/services/utils/validation.service.spec.ts` |  |
| 16 | `front-pvzf-modding/src/app/services/utils/display-service.spec.ts` |  |
| 16 | `front-pvzf-modding/src/app/components/admin/charts/bars-h/bars-h.html` |  |
| 15 | `front-pvzf-modding/src/app/components/admin/charts/sparkline/sparkline.html` |  |
| 15 | `front-pvzf-modding/src/app/components/shared/skeleton/skeleton-card.ts` |  |
| 15 | `front-pvzf-modding/src/app/components/payment/donation-cancel/donation-cancel.component.ts` |  |
| 15 | `front-pvzf-modding/src/app/components/payment/donation-success/donation-success.component.html` |  |
| 15 | `front-pvzf-modding/src/app/components/payment/donation-success/donation-success.component.ts` |  |
| 15 | `front-pvzf-modding/src/app/components/misc/lang-shell/lang-shell.component.ts` |  |
| 14 | `front-pvzf-modding/src/app/guards/is-moderator.guard.ts` |  |
| 14 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/components/admin-panel/admin-panel.css` |  |
| 14 | `front-pvzf-modding/src/app/components/misc/home/hero-elem/hero-elem.html` |  |
| 14 | `front-pvzf-modding/src/app/guards/is-admin.guard.ts` |  |
| 14 | `front-pvzf-modding/src/app/guards/is-moddeur.guard.ts` |  |
| 14 | `front-pvzf-modding/src/app/components/admin/admin-dashboard/components/admin-kpi-card/admin-kpi-card.css` |  |
| 14 | `front-pvzf-modding/src/app/pipe/truncate-pip.ts` |  |
| 13 | `front-pvzf-modding/src/app/components/misc/home/cta-register-login/cta-register-login.ts` |  |
| 13 | `front-pvzf-modding/src/app/components/shared/block-renderer/block-renderer.css` |  |
| 13 | `front-pvzf-modding/src/app/components/shared/skeleton/skeleton-card.html` |  |
| 12 | `front-pvzf-modding/src/app/models/interface/paged.ts` |  |
| 10 | `front-pvzf-modding/src/app/components/shared/prog-bar/prog-bar.html` |  |
| 9 | `front-pvzf-modding/src/app/models/interface/toast.model.ts` |  |
| 8 | `front-pvzf-modding/src/app/guards/auth.guard.ts` |  |
| 8 | `front-pvzf-modding/src/main.server.ts` |  |
| 6 | `front-pvzf-modding/src/app/components/auth/verify-email/verify-email.component.css` |  |
| 6 | `front-pvzf-modding/src/environments/environment.prod.ts` |  |
| 6 | `front-pvzf-modding/src/environments/environment.ts` |  |
| 6 | `front-pvzf-modding/src/main.ts` |  |
| 6 | `front-pvzf-modding/src/environments/environment.test.ts` |  |
| 6 | `front-pvzf-modding/src/app/models/tutorial/progress.model.ts` |  |
| 6 | `front-pvzf-modding/src/app/components/auth/register/register.component.css` |  |
| 5 | `front-pvzf-modding/src/app/components/auth/login/login.component.css` |  |
| 5 | `front-pvzf-modding/src/app/components/auth/confirm-email/confirm-email.component.css` |  |
| 5 | `front-pvzf-modding/src/app/components/auth/forgot-password/forgot-password.component.css` |  |
| 5 | `front-pvzf-modding/src/app/components/auth/reset-password/reset-password.component.css` |  |
| 3 | `front-pvzf-modding/src/app/components/shared/skeleton/skeleton-lines.html` |  |
| 3 | `front-pvzf-modding/src/app/components/shared/role-badge/role-badge.component.html` |  |
| 2 | `front-pvzf-modding/src/app/components/shared/form-action/form-action.component.css` |  |
| 1 | `front-pvzf-modding/src/app/components/user/profil/edit-email/edit-email.component.css` |  |
| 0 | `front-pvzf-modding/src/app/components/user/profil/edit-password/edit-password.component.css` |  |
| 0 | `front-pvzf-modding/src/app/components/shared/password-input/password-input.component.css` |  |
| 0 | `front-pvzf-modding/src/app/components/user/profil/edit-name/edit-name.component.css` |  |
| 0 | `front-pvzf-modding/src/app/components/user/profil/delete-account/delete-account.component.css` |  |
| 0 | `front-pvzf-modding/src/app/components/user/profil/edit-slug/edit-slug.component.css` |  |
