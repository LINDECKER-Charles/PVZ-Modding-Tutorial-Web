# Section Tutoriel (cursus structuré) + rôle MODDER — Spécification d'implémentation

> Cible : backend `back-pvzf-modding` (ASP.NET Core, .NET 10, EF Core + PostgreSQL) + front Angular.
> Complète : [`docs/forum-system.md`](./forum-system.md) (rôle MODDER, `CodeSnippet`, slugs) et [`docs/i18n-system.md`](./i18n-system.md) (langue du contenu).
> Statut : conception (MVP). Dernière maj : 2026-06-08.

---

## 1. Objectif et périmètre

Deux espaces **distincts et complémentaires** cohabitent sur le site :

| | **Forum** | **Tutoriel** (cette doc) |
|---|---|---|
| Nature | Discussions, questions, tutos « informels » | **Cursus officiel structuré** |
| Structure | Topics à plat (type `question` / `tutorial`) | Cursus unique → **Modules** → **Mini-cours** |
| Qui écrit | Tous (questions) / MODDER+ (topic type tuto) | **MODDER+ uniquement** |
| Interaction | Commentaires + réactions | Lecture (discussion renvoyée au forum) |

> **Décision actée** : on **garde** le type `tutorial` du forum (tutos communautaires rapides, postés comme topics) **en plus** de cette section structurée. Le forum sert l'informel et le social ; la section Tutoriel sert le **contenu pédagogique de référence**, organisé et ordonné. Les deux s'appuient sur le même rôle MODDER.

**Hiérarchie retenue** : un **cursus global unique** (pas d'entité « cursus » : les modules de premier niveau **sont** le cursus) →

```
Cursus (implicite, global)
└── Module  (ordonné)            ex: « 1. Prise en main », « 2. Scripting Lua »
    └── Lesson / Mini-cours (ordonné)   ex: « 1.1 Installer l'environnement »
        └── corps Markdown + extraits de code
```

**MVP** : contenu en **Markdown** (avec blocs de code ```), mêmes règles de rendu/sécurité que le forum. Les extras (extraits `CodeSnippet` structurés, suivi de progression, quiz…) sont listés en §10 comme évolutions.

---

## 2. Rôle MODDER et son attribution

Le rôle `MODDER` est défini dans [`forum-system.md` §2.1](./forum-system.md) (rang 2, entre `USER` et `ADMIN`, policies `ModderPolicy` / `AdminPolicy`). Rappel du rang :

```
BANNED(0) < USER(1) < MODDER(2) < ADMIN(3) < SUPER_ADMIN(4)
```

### 2.1 « Seuls les administrateurs donnent le rôle MODDER »

L'endpoint actuel `PATCH /api/admin/{userEmail}/role` (`AdminController.PatchUserRole`) est restreint à **`[Authorize(Roles = Roles.SuperAdmin)]`**. Pour permettre à un **ADMIN** d'attribuer `MODDER`, on **assouplit** cet endpoint sans ouvrir d'escalade :

- passer l'attribut à **`[Authorize(Roles = Roles.AdminPolicy)]`** (ADMIN + SUPER_ADMIN) ;
- ajouter un garde **`CanActOn`** : un acteur ne peut attribuer/retirer qu'un rôle **strictement inférieur** à son propre rang, **et** ne peut agir que sur une cible qu'il surclasse. Concrètement un ADMIN peut donner/retirer `MODDER` et `USER`, mais **pas** `ADMIN` ni `SUPER_ADMIN` ;
- conserver les protections existantes : `SUPER_ADMIN` non assignable via l'API, cible `SUPER_ADMIN` intouchable, interdiction de modifier son propre rôle.

```csharp
[Authorize(Roles = Roles.AdminPolicy)]   // était SuperAdmin
[HttpPatch("{userEmail}/role")]
public async Task<IActionResult> PatchUserRole([FromBody] UpdateUserRoleRequest request, string userEmail)
{
    if (!Roles.IsValid(request.Role))
        return BadRequest(new { message = "Rôle invalide." });

    if (request.Role == Roles.SuperAdmin)
        return BadRequest(new { message = "Le rôle SUPER_ADMIN ne peut être assigné via l'API." });

    string normalized = EmailNormalizer.Normalize(userEmail) ?? string.Empty;
    User? user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalized);
    if (user == null) return NotFound(new { message = "Utilisateur introuvable" });

    if (user.Role == Roles.SuperAdmin) return Forbid();
    if (IsSelf(user)) return BadRequest(new { message = "Impossible de modifier son propre rôle." });

    // NOUVEAU : pas d'attribution d'un rôle >= à son propre rang, ni d'action sur une cible non surclassée.
    string? actor = CurrentRole();
    if (Roles.Rank(request.Role) >= Roles.Rank(actor)) return Forbid();
    if (!Roles.CanActOn(actor, user.Role)) return Forbid();

    string previousRole = user.Role;
    user.Role = request.Role;
    await _context.SaveChangesAsync();

    await _auditLogger.LogAsync("ADMIN_ROLE_CHANGED", CurrentUserId(),
        $"Role of {user.Email} changed from {previousRole} to {user.Role}");
    return Ok(new { message = "Rôle mis à jour.", role = user.Role });
}
```

> Attribuer le rôle = `PATCH /api/admin/{email}/role` avec `{ "role": "MODDER" }`. Le retrait = repasser `USER`. Côté front : action « Promouvoir modeur » dans le panneau admin de gestion des utilisateurs.

### 2.2 Matrice d'autorisation de la section Tutoriel

| Action | USER | MODDER | ADMIN+ |
|---|:--:|:--:|:--:|
| Lire modules / mini-cours **publiés** | ✅ (public) | ✅ | ✅ |
| Voir les brouillons (`Draft`) | ❌ | ✅ (les siens + tous) | ✅ |
| Créer / éditer un module | ❌ | ✅ | ✅ |
| Créer / éditer un mini-cours | ❌ | ✅ | ✅ |
| Réordonner modules / mini-cours | ❌ | ✅ | ✅ |
| Publier / dépublier | ❌ | ✅ | ✅ |
| **Supprimer** un module / mini-cours | ❌ | ❌ | ✅ |

Justification : MODDER **contribue** (création, édition, organisation, publication) ; la **suppression** (destructive, perte de contenu communautaire) est réservée à ADMIN+. Lecture publique limitée au statut `Published`.

---

## 3. Modèle de données

Nouveau dossier `Domain/Entities/Tutorial/`. Conventions identiques à l'existant (`[Key] int Id`, `[MaxLength]`, `CreatedAt = UtcNow`, enums `snake_case` via `SnakeCaseLowerEnumConverter`, slugs uniques indexés, langue de contenu façon i18n).

### 3.1 Vue d'ensemble

```
Module 1───* Lesson
  │            │
  └─ Author (User)   └─ Author (User)
  └─ Language        └─ (langue héritée du module)
  └─ TranslationGroupId? (lie les versions traduites d'un module)
```

### 3.2 Enums

```csharp
// Domain/Entities/Tutorial/TutorialEnums.cs
public enum ContentStatus { Draft, Published, Archived }
```

(`Archived` = retiré de l'affichage public sans suppression.)

### 3.3 `Module`

Élément de premier niveau du cursus (le cursus global = la liste ordonnée des modules publiés).

```csharp
public class Module
{
    [Key] public int Id { get; set; }

    [Required, MaxLength(80)]  public required string Slug { get; set; }   // unique
    [Required, MaxLength(150)] public required string Title { get; set; }
    [MaxLength(500)]           public string? Summary { get; set; }        // description courte (markdown léger)

    [Required] public int Order { get; set; } = 0;                          // ordre dans le cursus
    [Required] public ContentStatus Status { get; set; } = ContentStatus.Draft;

    // i18n : langue du module (cf. i18n-system.md). Les mini-cours en héritent.
    [Required, MaxLength(10)] public required string Language { get; set; }
    public Guid? TranslationGroupId { get; set; }   // partagé entre versions traduites d'un même module

    public int  AuthorId { get; set; }
    public User Author   { get; set; } = null!;

    [Required] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
```

### 3.4 `Lesson` (mini-cours)

L'unité pédagogique = un article. Corps Markdown (MVP), enrichissable.

```csharp
public class Lesson
{
    [Key] public int Id { get; set; }

    public int    ModuleId { get; set; }
    public Module Module   { get; set; } = null!;

    [Required, MaxLength(90)]  public required string Slug { get; set; }    // unique
    [Required, MaxLength(160)] public required string Title { get; set; }
    [MaxLength(300)]           public string? Summary { get; set; }

    [Required] public required string BodyMarkdown { get; set; }            // colonne text
    [Required] public int Order { get; set; } = 0;                          // ordre dans le module
    [Required] public ContentStatus Status { get; set; } = ContentStatus.Draft;

    // Durée de lecture estimée (min), calculée à l'enregistrement (optionnel, utile UX).
    public int? ReadingMinutes { get; set; }

    public int  AuthorId { get; set; }
    public User Author   { get; set; } = null!;

    [Required] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
```

> **Langue** : la `Lesson` hérite de `Module.Language` (pas de champ propre) — un module FR ne contient que des mini-cours FR. La traduction d'un module entier passe par un autre `Module` lié via `TranslationGroupId`.

> **Extraits de code structurés** : pour le MVP, le code vit dans le `BodyMarkdown` (blocs ``` avec langage). Si on veut plus tard la même entité `CodeSnippet` que le forum, la rendre **polymorphe** (`TopicId?` / `LessonId?` + check constraint, façon `Reaction`) plutôt que de dupliquer la table. Voir §10.

### 3.5 Configuration EF (`AppDbContext.OnModelCreating`)

```csharp
public DbSet<Module> Modules { get; set; }
public DbSet<Lesson> Lessons { get; set; }
```

```csharp
// Slugs uniques
modelBuilder.Entity<Module>().HasIndex(m => m.Slug).IsUnique();
modelBuilder.Entity<Lesson>().HasIndex(l => l.Slug).IsUnique();

// Enum snake_case
modelBuilder.Entity<Module>().Property(m => m.Status)
    .HasConversion(new SnakeCaseLowerEnumConverter<ContentStatus>()).HasMaxLength(20);
modelBuilder.Entity<Lesson>().Property(l => l.Status)
    .HasConversion(new SnakeCaseLowerEnumConverter<ContentStatus>()).HasMaxLength(20);

// Module -> auteur
modelBuilder.Entity<Module>()
    .HasOne(m => m.Author).WithMany()
    .HasForeignKey(m => m.AuthorId)
    .OnDelete(DeleteBehavior.Restrict);   // on ne perd pas le cursus si un auteur part

// Lesson -> module (cascade) + auteur (restrict)
modelBuilder.Entity<Lesson>()
    .HasOne(l => l.Module).WithMany(m => m.Lessons)
    .HasForeignKey(l => l.ModuleId)
    .OnDelete(DeleteBehavior.Cascade);
modelBuilder.Entity<Lesson>()
    .HasOne(l => l.Author).WithMany()
    .HasForeignKey(l => l.AuthorId)
    .OnDelete(DeleteBehavior.Restrict);

// Index de listing (cursus par langue, ordonné, publié)
modelBuilder.Entity<Module>().HasIndex(m => new { m.Language, m.Status, m.Order });
modelBuilder.Entity<Lesson>().HasIndex(l => new { l.ModuleId, l.Status, l.Order });
```

> `OnDelete(Restrict)` sur les auteurs : aujourd'hui un compte est supprimé en cascade (cf. `AppDbContext` actuel). Pour le contenu de référence, on **préfère bloquer/anonymiser** la suppression d'un compte auteur plutôt que d'effacer des mini-cours. Voir le point ouvert « suppression de compte » de `forum-system.md §11` — à harmoniser (rendre `AuthorId` nullable + `SetNull` est l'option recommandée).

### 3.6 Migration

```bash
dotnet ef migrations add AddTutorialSystem
dotnet ef database update
```

---

## 4. DTOs (records) — `API Layer/Dtos/Tutorial/`

```csharp
// Entrées
public record CreateModuleRequest(string Title, string? Summary, string? Language, bool Publish);
public record UpdateModuleRequest(string? Title, string? Summary, ContentStatus? Status);

public record CreateLessonRequest(string Title, string? Summary, string BodyMarkdown, bool Publish);
public record UpdateLessonRequest(string? Title, string? Summary, string? BodyMarkdown, ContentStatus? Status);

public record ReorderRequest(IReadOnlyList<int> OrderedIds);   // modules ou lessons d'un module

// Sorties
public record ModuleListItem(
    int Id, string Slug, string Title, string? Summary, int Order,
    string Language, int LessonCount, ContentStatus Status);

public record ModuleDetail(
    int Id, string Slug, string Title, string? Summary, int Order, string Language,
    ContentStatus Status, UserPreview Author, DateTime CreatedAt, DateTime? UpdatedAt,
    IReadOnlyList<LessonListItem> Lessons);

public record LessonListItem(
    int Id, string Slug, string Title, string? Summary, int Order,
    int? ReadingMinutes, ContentStatus Status);

public record LessonDetail(
    int Id, string Slug, int ModuleId, string ModuleSlug, string Title, string? Summary,
    string BodyMarkdown, int Order, int? ReadingMinutes, ContentStatus Status,
    string Language, UserPreview Author, DateTime CreatedAt, DateTime? UpdatedAt,
    LessonNav? Previous, LessonNav? Next);     // navigation cours précédent/suivant

public record LessonNav(string Slug, string Title);

public record TutorialQuery(string? Language = null, bool AllLanguages = false, bool IncludeDrafts = false);
```

`UserPreview` réutilisé depuis `Dtos/Users`. Style de réponse identique au boilerplate (`Ok(new { message, data })`).

---

## 5. Services — `Infrastructure/Services/Application/Tutorial/`

Renvoient `ServiceResult` (commandes) ou DTO/`PagedResult<T>` (requêtes), cf. convention `forum-system.md §5.1` (ajout recommandé d'un `ServiceResult<T>` pour renvoyer l'objet créé).

- **`IModuleService`** : `Create`, `Update`, `Delete` (ADMIN+), `Reorder`, `Publish/Unpublish`, `GetBySlug`, `ListCurriculum(lang)`.
- **`ILessonService`** : `Create(moduleId, …)`, `Update`, `Delete` (ADMIN+), `Reorder(moduleId, …)`, `Publish/Unpublish`, `GetBySlug` (+ calcul prev/next dans le module), `ReadingMinutes`.

Règles clés dans les services :
- contrôle de rôle : création/édition/réordonnancement ⇒ rang ≥ `MODDER` ; suppression ⇒ rang ≥ `ADMIN` ;
- slug : réutiliser `SlugService.Normalize` + génération unique (généraliser `ISlugService` pour les tables `Modules`/`Lessons`, cf. `forum-system.md §5.2`) ;
- langue : `Module.Language` = valeur fournie si supportée (`SupportedLanguages.IsSupported`), sinon `PreferredLanguage` de l'auteur ; `Lesson` hérite ;
- `Order` : à la création, `max(Order)+1` dans le scope (cursus pour module, module pour lesson) ; `Reorder` réécrit les positions en une transaction ;
- `ReadingMinutes` : estimation simple (`nbMots / 200`) calculée à l'enregistrement.

```csharp
// Garde de rôle réutilisable (ex.)
if (Roles.Rank(actorRole) < Roles.Rank(Roles.Modder))
    return ServiceResult.Fail("Réservé aux modeurs.");
```

---

## 6. Controllers & endpoints — `API Layer/Controllers/Tutorial/`

Attributs habituels : `[ApiController]`, `[Route("api/[controller]")]`, `[RateLimit(n, minutes)]`, `[Authorize(...)]`. `userId`/`role`/`slug` lus dans les claims comme `UserController`.

**`ModuleController`** — `api/tutorial/modules`

| Méthode | Route | Auth | RateLimit | Rôle |
|---|---|---|---|---|
| GET | `/api/tutorial/modules` | public | `120, 1` | — (cursus publié, filtré langue) |
| GET | `/api/tutorial/modules/{slug}` | public | `120, 1` | — (module + ses mini-cours) |
| POST | `/api/tutorial/modules` | `[Authorize(Roles = ModderPolicy)]` | `20, 1` | MODDER+ |
| PATCH | `/api/tutorial/modules/{id}` | `[Authorize(Roles = ModderPolicy)]` | `30, 1` | MODDER+ |
| POST | `/api/tutorial/modules/reorder` | `[Authorize(Roles = ModderPolicy)]` | `20, 1` | MODDER+ |
| DELETE | `/api/tutorial/modules/{id}` | `[Authorize(Roles = AdminPolicy)]` | `10, 1` | ADMIN+ |

**`LessonController`** — `api/tutorial/lessons` (+ création nichée sous le module)

| Méthode | Route | Auth | RateLimit | Rôle |
|---|---|---|---|---|
| GET | `/api/tutorial/lessons/{slug}` | public | `120, 1` | — (mini-cours publié + prev/next) |
| POST | `/api/tutorial/modules/{moduleId}/lessons` | `[Authorize(Roles = ModderPolicy)]` | `20, 1` | MODDER+ |
| PATCH | `/api/tutorial/lessons/{id}` | `[Authorize(Roles = ModderPolicy)]` | `30, 1` | MODDER+ |
| POST | `/api/tutorial/modules/{moduleId}/lessons/reorder` | `[Authorize(Roles = ModderPolicy)]` | `20, 1` | MODDER+ |
| DELETE | `/api/tutorial/lessons/{id}` | `[Authorize(Roles = AdminPolicy)]` | `10, 1` | ADMIN+ |

Notes :
- les routes GET publiques ne renvoient que le statut `Published`, **sauf** si l'appelant est MODDER+ et passe `?includeDrafts=true` (prévisualisation) ;
- la langue de filtrage du cursus suit la même logique que le forum (cf. `i18n-system.md §5.4`) : défaut = langue de l'appelant, `?allLanguages=true` pour tout voir ;
- `[Authorize(Roles = ModderPolicy)]` suffit comme première barrière ; le service revalide le rang (le claim peut avoir ≤ 5 min de retard).

---

## 7. i18n

- `Module.Language` filtre le cursus par langue (un FR voit le cursus FR). Réutilise `SupportedLanguages` et le `LanguageResolver` de `i18n-system.md`.
- `TranslationGroupId` relie les versions traduites d'un module → le front propose « ce module en : FR · EN · ES ».
- Si aucun module publié dans la langue de l'utilisateur : afficher un bandeau + repli sur `en` plutôt qu'une page vide (cf. points ouverts i18n).
- Les libellés d'**interface** de la section (« Module », « Mini-cours », « Précédent/Suivant »…) passent par les clés JSON front (`tutorial.*`), pas en dur.

---

## 8. Sécurité & rendu (Markdown)

Identique au forum (cf. `forum-system.md §6`) : on **stocke le Markdown brut**, le rendu + la sanitization (DOMPurify) + la coloration syntaxique se font **côté Angular** ; l'API reste « Markdown in / Markdown out ». Validations serveur : `Title` 3–160, `Summary` ≤ 300/500, `BodyMarkdown` ≤ ~80 000 car. (un mini-cours peut être long), rejet si vide après `Trim`. Le code de langue n'est jamais utilisé pour construire un chemin sans `SupportedLanguages.IsSupported`.

---

## 9. Audit

Via `IAuditLogger.LogAsync` : `MODULE_CREATED`, `MODULE_UPDATED`, `MODULE_PUBLISHED`, `MODULE_REORDERED`, `MODULE_DELETED`, `LESSON_CREATED`, `LESSON_UPDATED`, `LESSON_PUBLISHED`, `LESSON_REORDERED`, `LESSON_DELETED`. L'attribution du rôle réutilise `ADMIN_ROLE_CHANGED` (existant).

---

## 10. Plan d'implémentation par phases (MVP d'abord)

**Phase 0 — Rôle MODDER attribuable par les admins**
Appliquer la mise à jour de `Roles.cs` (cf. forum-system §2.1) **et** l'assouplissement de `PatchUserRole` (§2.1 ci-dessus : `AdminPolicy` + gardes `CanActOn`/rang). Action front « Promouvoir modeur ». Aucune migration.

**Phase 1 — MVP cursus (lecture + écriture Markdown)**
Entités `Module` + `Lesson` ; migration `AddTutorialSystem` ; `ModuleService` + `LessonService` (CRUD, slugs, ordre, publish, contrôle de rôle) ; `ModuleController` + `LessonController` ; DTOs ; intégration `SupportedLanguages` pour la langue. Front : page « Tutoriel » (sommaire des modules → mini-cours), lecteur Markdown sécurisé (réutilise le composant du forum), éditeur réservé MODDER+.

**Phase 2 — Organisation & confort**
Réordonnancement drag-and-drop (endpoints `reorder`), brouillons + prévisualisation (`includeDrafts`), navigation précédent/suivant, durée de lecture, fil d'Ariane.

**Phase 3 — i18n du cursus**
`TranslationGroupId` + sélecteur de langue par module, repli si langue absente, clés `tutorial.*` dans les JSON.

**Phase 4 — Enrichissements (post-MVP)**
- `CodeSnippet` **polymorphe** partagé avec le forum (`TopicId?`/`LessonId?` + check constraint) pour des blocs de code structurés (langage, fichier, copier-coller).
- Bouton « Discuter de ce mini-cours » → crée/lie un topic forum (type `question`) rattaché à la `Lesson`.
- **Suivi de progression** : table `LessonProgress(UserId, LessonId, CompletedAt)` + barre d'avancement du cursus.
- Pièces jointes / images via `IFileUploadService` (déjà présent).
- Quiz de fin de module, prérequis entre modules, badges « cursus terminé ».

---

## 11. Points ouverts

- **Suppression de compte d'un auteur** : harmoniser avec le forum — recommandé d'anonymiser (`AuthorId` nullable + `OnDelete(SetNull)` partout) pour ne jamais perdre de contenu de référence ; sinon `Restrict` bloque la suppression tant que l'auteur a du contenu.
- **Un seul cursus vs plusieurs** : on démarre avec un cursus global (modules à plat). Si le besoin de plusieurs cursus thématiques apparaît, ajouter une entité `Track`/`Course` au-dessus des modules sans casser le modèle (les modules gagnent un `TrackId?`).
- **Visibilité des brouillons entre modeurs** : tous les MODDER voient tous les brouillons (collaboration) — confirmé par défaut ; sinon restreindre à l'auteur.
```
