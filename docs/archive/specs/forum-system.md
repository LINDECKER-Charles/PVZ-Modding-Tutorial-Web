# Système de forum / tutoriels — Spécification d'implémentation

> **Archivé** — fonctionnalité **implémentée** (entités, services, contrôleurs, front). Conservé comme référence de conception. Déplacé le 2026-06-08.

> Cible : backend `back-pvzf-modding` (ASP.NET Core, .NET 10, EF Core + PostgreSQL, JWT par cookie, Angular en front).
> Statut : conception, prêt à implémenter (phase 1).
> Auteur de la spec : à compléter — Dernière maj : 2026-06-08.

---

## 1. Objectif

Construire au-dessus du boilerplate d'authentification un espace communautaire orienté **modding PVZ**. Le cœur est un système de **topics** servant de tutoriels et de fil d'entraide, avec interaction sociale (commentaires, réponses imbriquées, réactions emoji). Les tutoriels doivent rendre proprement des **extraits de code** structurés (langage, fichier, code).

On reste fidèle à l'architecture existante : Clean Architecture en trois couches (`API Layer` / `Domain` / `Infrastructure`), DTOs en `record`, services renvoyant `ServiceResult`, autorisation par rôles + rang, `RateLimit` sur chaque endpoint, `AuditLogger` sur les mutations sensibles, notifications via `NotificationService` + SignalR.

### Décisions actées

| Sujet | Décision |
|---|---|
| Réactions | Réactions **multiples (emoji)** sur topics **et** commentaires |
| Format du contenu | **Markdown** pour le corps + entité **`CodeSnippet`** structurée attachable au topic |
| Qui crée quoi | **MODDEUR/ADMIN** créent des **tutoriels** ; les **USERs** ouvrent des topics de type **question/entraide** |
| Livrable doc | Markdown versionné dans `docs/` |

---

## 2. Rôles et autorisations

### 2.1 Nouveau rôle `MODDER`

Le boilerplate définit `USER / BANNED / ADMIN / SUPER_ADMIN` dans `Domain/Authorization/Roles.cs`. On insère `MODDER` **entre** `USER` et `ADMIN`. Le rôle étant stocké en `string` sur `User.Role`, **aucune migration n'est nécessaire** — c'est un changement de code pur (+ éventuellement une promotion manuelle d'utilisateurs existants).

```csharp
// Domain/Authorization/Roles.cs (version mise à jour)
public static class Roles
{
    public const string Banned     = "BANNED";
    public const string User       = "USER";
    public const string Modder     = "MODDER";
    public const string Admin      = "ADMIN";
    public const string SuperAdmin = "SUPER_ADMIN";

    // Policies réutilisables dans [Authorize(Roles = ...)]
    public const string ModderPolicy = Modder + "," + Admin + "," + SuperAdmin;
    public const string AdminPolicy  = Admin + "," + SuperAdmin;

    public static int Rank(string? role) => role switch
    {
        SuperAdmin => 4,
        Admin      => 3,
        Modder     => 2,
        User       => 1,
        Banned     => 0,
        _          => 1
    };

    public static bool IsValid(string? role) =>
        role is User or Banned or Modder or Admin or SuperAdmin;

    // L'acteur doit STRICTEMENT surclasser la cible (inchangé).
    public static bool CanActOn(string? actorRole, string? targetRole) =>
        Rank(actorRole) > Rank(targetRole);

    public static string? RoleOf(ClaimsPrincipal principal) =>
        principal.FindFirst(ClaimTypes.Role)?.Value;
}
```

> Tout code existant qui compare un rang à `Roles.Rank(Roles.Admin)` reste correct car Admin passe de 2 → 3 mais la comparaison est relative. Vérifier toutefois les éventuels `== 2` codés en dur (il n'y en a pas dans le boilerplate actuel).

Le claim de rôle est déjà émis dans le JWT (`ClaimTypes.Role`), donc `[Authorize(Roles = ...)]` fonctionne immédiatement pour `MODDER`.

### 2.2 Matrice d'autorisation

| Action | BANNED | USER | MODDER | ADMIN+ |
|---|:--:|:--:|:--:|:--:|
| Lire topics / commentaires (publiés) | OK (public) | OK | OK | OK |
| Créer un topic **question** | NON | OK | OK | OK |
| Créer un topic **tutoriel** | NON | NON | OK | OK |
| Éditer / supprimer **son** topic | NON | OK | OK | OK |
| Éditer / supprimer **n'importe quel** topic | NON | NON | NON | OK |
| Épingler / verrouiller un topic | NON | NON | NON | OK |
| Commenter | NON | OK | OK | OK |
| Éditer / supprimer **son** commentaire | NON | OK | OK | OK |
| Supprimer **n'importe quel** commentaire (modération) | NON | NON | OK | OK |
| Marquer une réponse comme « solution » | NON | OK (sur **sa** question) | OK | OK |
| Réagir (emoji) | NON | OK | OK | OK |
| Gérer catégories / tags | NON | NON | NON | OK |

Règles transverses :
- Un utilisateur `BANNED` (rang 0) est rejeté sur toute mutation. À vérifier dans les services en plus de `[Authorize]` (le claim de rôle peut être obsolète d'au plus 5 min, durée de vie de l'access_token).
- La distinction propriétaire vs modérateur s'appuie sur `Roles.Rank` / `Roles.CanActOn`, exactement comme `AdminController`.

---

## 3. Modèle de données

Nouveau dossier `Domain/Entities/Forum/`. Tables ajoutées au `AppDbContext`. Conventions reprises de l'existant : `[Key] int Id`, `[MaxLength]`, `CreatedAt = DateTime.UtcNow`, enums convertis en `snake_case` via `SnakeCaseLowerEnumConverter<T>`, slugs uniques indexés.

### 3.1 Vue d'ensemble (relations)

```
Category 1───* Topic *───* Tag         (via TopicTag)
                │
                ├──* CodeSnippet        (cascade)
                ├──* Comment            (cascade) ──* Comment (réponses, self-ref)
                └──* Reaction           (cible = Topic)
Comment ────────────────────────────────* Reaction (cible = Comment)
User 1──* Topic / Comment / Reaction    (auteur)
```

### 3.2 Enums

```csharp
// Domain/Entities/Forum/ForumEnums.cs
public enum TopicType   { Tutorial, Question }
public enum TopicStatus { Draft, Published, Archived }   // Archived = masqué/modéré
public enum ReactionType { ThumbsUp, Heart, Tada, Rocket, Eyes, Bug }
```

Stockés en `snake_case` (`tutorial`, `thumbs_up`, …) — cohérent avec `Donation.Type` / `Donation.Status` et le `JsonStringEnumConverter(SnakeCaseLower)` global déjà configuré dans `Program.cs`.

### 3.3 `Topic`

```csharp
public class Topic
{
    [Key] public int Id { get; set; }

    [Required, MaxLength(80)]  public required string Slug { get; set; }   // unique
    [Required, MaxLength(200)] public required string Title { get; set; }

    [Required] public TopicType   Type   { get; set; } = TopicType.Question;
    [Required] public TopicStatus Status { get; set; } = TopicStatus.Published;

    // Corps en Markdown brut. Pas de MaxLength EF -> colonne text. Limite applicative (cf. §6).
    [Required] public required string BodyMarkdown { get; set; }

    [MaxLength(280)] public string? Excerpt { get; set; }   // résumé optionnel pour les listes

    public int  AuthorId { get; set; }
    public User Author   { get; set; } = null!;

    public int?     CategoryId { get; set; }
    public Category? Category  { get; set; }

    [Required] public bool IsPinned  { get; set; } = false;
    [Required] public bool IsLocked  { get; set; } = false;   // verrouillé = plus de nouveaux commentaires
    [Required] public int  ViewCount { get; set; } = 0;

    // Question résolue : id du commentaire marqué comme solution (null sinon).
    public int? AcceptedAnswerId { get; set; }

    [Required] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // i18n : langue du contenu (filtrage par langue). Cf. docs/i18n-system.md §4.2.
    [Required, MaxLength(10)] public required string Language { get; set; }

    public ICollection<CodeSnippet> CodeSnippets { get; set; } = new List<CodeSnippet>();
    [JsonIgnore] public ICollection<Comment>  Comments  { get; set; } = new List<Comment>();
    [JsonIgnore] public ICollection<Reaction> Reactions { get; set; } = new List<Reaction>();
    [JsonIgnore] public ICollection<TopicTag> TopicTags { get; set; } = new List<TopicTag>();
}
```

### 3.4 `CodeSnippet`

Bloc de code structuré attaché à un tutoriel (mais utilisable sur n'importe quel topic). Le corps Markdown peut référencer le snippet, ou le front les affiche en pièces jointes ordonnées.

```csharp
public class CodeSnippet
{
    [Key] public int Id { get; set; }

    public int   TopicId { get; set; }
    public Topic Topic   { get; set; } = null!;

    [MaxLength(120)] public string? Title    { get; set; }   // ex: "PlantFactory.cs"
    [MaxLength(120)] public string? FileName { get; set; }   // chemin/nom de fichier optionnel
    [Required, MaxLength(30)] public required string Language { get; set; } // ex: "csharp", "lua"

    [Required] public required string Code { get; set; }     // code brut (colonne text)
    [Required] public int Order { get; set; } = 0;           // ordre d'affichage
}
```

### 3.5 `Comment` (imbriqué, 1 niveau de réponses recommandé)

```csharp
public class Comment
{
    [Key] public int Id { get; set; }

    public int   TopicId { get; set; }
    public Topic Topic   { get; set; } = null!;

    public int  AuthorId { get; set; }
    public User Author   { get; set; } = null!;

    // Réponse à un autre commentaire (self-ref). Null = commentaire racine.
    public int?     ParentCommentId { get; set; }
    public Comment? ParentComment   { get; set; }
    [JsonIgnore] public ICollection<Comment> Replies { get; set; } = new List<Comment>();

    [Required] public required string BodyMarkdown { get; set; }

    // Soft delete : on conserve la ligne pour ne pas casser les fils, on masque le contenu.
    [Required] public bool IsDeleted { get; set; } = false;

    [Required] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    [JsonIgnore] public ICollection<Reaction> Reactions { get; set; } = new List<Reaction>();
}
```

> **Profondeur** : on limite à **un niveau** de réponse (racine → réponse). Une réponse à une réponse est rattachée au commentaire racine. Cela évite l'arbre infini et simplifie le rendu. La colonne `ParentCommentId` reste générique si on veut assouplir plus tard.

### 3.6 `Reaction` (polymorphe : topic OU commentaire)

On suit le style « table unique + check constraint » déjà employé pour `FriendRequest`. Exactement **une** des deux FK (`TopicId`, `CommentId`) est renseignée.

```csharp
public class Reaction
{
    [Key] public int Id { get; set; }

    public int  UserId { get; set; }
    public User User   { get; set; } = null!;

    public int?     TopicId { get; set; }
    public Topic?   Topic   { get; set; }

    public int?      CommentId { get; set; }
    public Comment?  Comment   { get; set; }

    [Required] public ReactionType Type { get; set; }
    [Required] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
```

Contraintes (cf. configuration EF §3.8) :
- check « exactement une cible » : `(TopicId IS NOT NULL) <> (CommentId IS NOT NULL)` ;
- unicité d'une réaction par utilisateur/cible/type via deux index filtrés (un par cible).

> **Alternative envisagée** : deux tables `TopicReaction` / `CommentReaction`. Plus simple en FK/cascade mais duplique la logique service. On retient la table unique pour rester homogène avec `FriendRequest` et mutualiser `ReactionService`.

### 3.7 `Category`, `Tag`, `TopicTag`

```csharp
public class Category
{
    [Key] public int Id { get; set; }
    [Required, MaxLength(60)]  public required string Slug { get; set; }  // unique
    [Required, MaxLength(60)]  public required string Name { get; set; }
    [MaxLength(255)]           public string? Description { get; set; }
    [Required] public int Order { get; set; } = 0;
}

public class Tag
{
    [Key] public int Id { get; set; }
    [Required, MaxLength(40)] public required string Slug { get; set; }   // unique
    [Required, MaxLength(40)] public required string Name { get; set; }
    [JsonIgnore] public ICollection<TopicTag> TopicTags { get; set; } = new List<TopicTag>();
}

public class TopicTag   // table de jointure many-to-many
{
    public int TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public int TagId { get; set; }
    public Tag  Tag  { get; set; } = null!;
}
```

### 3.8 Configuration EF (`AppDbContext.OnModelCreating`)

Ajouts (les `DbSet` correspondants sont déclarés en haut du contexte) :

```csharp
public DbSet<Topic> Topics { get; set; }
public DbSet<CodeSnippet> CodeSnippets { get; set; }
public DbSet<Comment> Comments { get; set; }
public DbSet<Reaction> Reactions { get; set; }
public DbSet<Category> Categories { get; set; }
public DbSet<Tag> Tags { get; set; }
public DbSet<TopicTag> TopicTags { get; set; }
```

```csharp
// --- Slugs uniques ---
modelBuilder.Entity<Topic>().HasIndex(t => t.Slug).IsUnique();
modelBuilder.Entity<Category>().HasIndex(c => c.Slug).IsUnique();
modelBuilder.Entity<Tag>().HasIndex(t => t.Slug).IsUnique();

// --- Enums en snake_case (comme Donation) ---
modelBuilder.Entity<Topic>().Property(t => t.Type)
    .HasConversion(new SnakeCaseLowerEnumConverter<TopicType>()).HasMaxLength(20);
modelBuilder.Entity<Topic>().Property(t => t.Status)
    .HasConversion(new SnakeCaseLowerEnumConverter<TopicStatus>()).HasMaxLength(20);
modelBuilder.Entity<Reaction>().Property(r => r.Type)
    .HasConversion(new SnakeCaseLowerEnumConverter<ReactionType>()).HasMaxLength(20);

// --- Topic : auteur, catégorie ---
modelBuilder.Entity<Topic>()
    .HasOne(t => t.Author).WithMany()
    .HasForeignKey(t => t.AuthorId)
    .OnDelete(DeleteBehavior.Cascade);   // suppression du compte -> ses topics partent
modelBuilder.Entity<Topic>()
    .HasOne(t => t.Category).WithMany()
    .HasForeignKey(t => t.CategoryId)
    .OnDelete(DeleteBehavior.SetNull);

// --- CodeSnippet ---
modelBuilder.Entity<CodeSnippet>()
    .HasOne(s => s.Topic).WithMany(t => t.CodeSnippets)
    .HasForeignKey(s => s.TopicId)
    .OnDelete(DeleteBehavior.Cascade);

// --- Comment : topic (cascade), auteur (restrict pour éviter cycles), self-ref ---
modelBuilder.Entity<Comment>()
    .HasOne(c => c.Topic).WithMany(t => t.Comments)
    .HasForeignKey(c => c.TopicId)
    .OnDelete(DeleteBehavior.Cascade);
modelBuilder.Entity<Comment>()
    .HasOne(c => c.Author).WithMany()
    .HasForeignKey(c => c.AuthorId)
    .OnDelete(DeleteBehavior.Restrict);  // on soft-delete le compte ? sinon gérer en amont
modelBuilder.Entity<Comment>()
    .HasOne(c => c.ParentComment).WithMany(c => c.Replies)
    .HasForeignKey(c => c.ParentCommentId)
    .OnDelete(DeleteBehavior.Restrict);

// --- Reaction : table unique polymorphe ---
modelBuilder.Entity<Reaction>()
    .HasOne(r => r.User).WithMany()
    .HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
modelBuilder.Entity<Reaction>()
    .HasOne(r => r.Topic).WithMany(t => t.Reactions)
    .HasForeignKey(r => r.TopicId).OnDelete(DeleteBehavior.Cascade);
modelBuilder.Entity<Reaction>()
    .HasOne(r => r.Comment).WithMany(c => c.Reactions)
    .HasForeignKey(r => r.CommentId).OnDelete(DeleteBehavior.Cascade);

modelBuilder.Entity<Reaction>().ToTable(t => t.HasCheckConstraint(
    "CK_Reaction_OneTarget",
    "((\"TopicId\" IS NOT NULL)::int + (\"CommentId\" IS NOT NULL)::int) = 1"));

// Une seule réaction d'un type donné par user et par cible.
modelBuilder.Entity<Reaction>()
    .HasIndex(r => new { r.UserId, r.TopicId, r.Type })
    .IsUnique().HasFilter("\"TopicId\" IS NOT NULL");
modelBuilder.Entity<Reaction>()
    .HasIndex(r => new { r.UserId, r.CommentId, r.Type })
    .IsUnique().HasFilter("\"CommentId\" IS NOT NULL");

// --- TopicTag : clé composite + cascade ---
modelBuilder.Entity<TopicTag>().HasKey(tt => new { tt.TopicId, tt.TagId });
modelBuilder.Entity<TopicTag>()
    .HasOne(tt => tt.Topic).WithMany(t => t.TopicTags)
    .HasForeignKey(tt => tt.TopicId).OnDelete(DeleteBehavior.Cascade);
modelBuilder.Entity<TopicTag>()
    .HasOne(tt => tt.Tag).WithMany(t => t.TopicTags)
    .HasForeignKey(tt => tt.TagId).OnDelete(DeleteBehavior.Cascade);

// Index de listing fréquents
modelBuilder.Entity<Topic>().HasIndex(t => new { t.Status, t.Type, t.CreatedAt });
modelBuilder.Entity<Comment>().HasIndex(c => new { c.TopicId, c.CreatedAt });
```

> `AcceptedAnswerId` reste une simple colonne `int?` sans FK formelle (évite la dépendance circulaire Topic↔Comment) ; l'intégrité est vérifiée en service (le commentaire doit appartenir au topic).

### 3.9 Migration

```bash
dotnet ef migrations add AddForumSystem
dotnet ef database update
```

Une seule migration pour tout le module est acceptable. Vérifier le check constraint généré (syntaxe Postgres `::int`) et ajuster manuellement dans la migration si EF ne le rend pas tel quel.

---

## 4. DTOs (records)

Dans `API Layer/Dtos/Forum/`. Style identique à `UserRecord.cs` (records compacts, pas d'exposition des entités EF).

```csharp
// Entrées
public record CreateTopicRequest(
    string Title,
    TopicType Type,
    string BodyMarkdown,
    string? Excerpt,
    int? CategoryId,
    IReadOnlyList<string>? Tags,
    IReadOnlyList<CodeSnippetInput>? Snippets,
    bool Publish);          // false => brouillon (Draft)

public record UpdateTopicRequest(
    string? Title, string? BodyMarkdown, string? Excerpt,
    int? CategoryId, IReadOnlyList<string>? Tags,
    IReadOnlyList<CodeSnippetInput>? Snippets);

public record CodeSnippetInput(string? Title, string? FileName, string Language, string Code, int Order);

public record CreateCommentRequest(string BodyMarkdown, int? ParentCommentId);
public record UpdateCommentRequest(string BodyMarkdown);

public record ToggleReactionRequest(ReactionTarget Target, int TargetId, ReactionType Type);
public enum ReactionTarget { Topic, Comment }

public record TopicQuery(
    int Limit = 20, int Offset = 0,
    TopicType? Type = null, string? Category = null, string? Tag = null,
    string? Search = null, string? Author = null,
    TopicSort Sort = TopicSort.Recent);
public enum TopicSort { Recent, Popular, MostCommented }

// Sorties
public record TopicListItem(
    int Id, string Slug, string Title, TopicType Type, string? Excerpt,
    UserPreview Author, string? CategoryName, IReadOnlyList<string> Tags,
    int CommentCount, int ReactionCount, bool IsPinned, bool IsLocked,
    bool IsResolved, DateTime CreatedAt);

public record TopicDetail(
    int Id, string Slug, string Title, TopicType Type, TopicStatus Status,
    string BodyMarkdown, UserPreview Author, string? CategoryName,
    IReadOnlyList<string> Tags, IReadOnlyList<CodeSnippetDto> Snippets,
    IReadOnlyList<ReactionSummary> Reactions, int ViewCount,
    bool IsPinned, bool IsLocked, int? AcceptedAnswerId,
    DateTime CreatedAt, DateTime? UpdatedAt);

public record CodeSnippetDto(int Id, string? Title, string? FileName, string Language, string Code, int Order);

public record CommentDto(
    int Id, int? ParentCommentId, UserPreview Author, string? BodyMarkdown,
    bool IsDeleted, bool IsAcceptedAnswer,
    IReadOnlyList<ReactionSummary> Reactions,
    DateTime CreatedAt, DateTime? UpdatedAt, IReadOnlyList<CommentDto> Replies);

// Compteur agrégé + ce que l'utilisateur courant a posé.
public record ReactionSummary(ReactionType Type, int Count, bool ReactedByMe);
```

`UserPreview` est réutilisé tel quel depuis `Dtos/Users`. Les listes paginées renvoient `PagedResult<TopicListItem>` (record existant `Dtos/PagedResult.cs`).

---

## 5. Services et endpoints

### 5.1 Services applicatifs (`Infrastructure/Services/Application/Forum/`)

Enregistrés `Scoped` dans `Program.cs`. Convention reprise de `FriendRequestService` :

- les **commandes** (create/update/delete/pin/lock…) renvoient `ServiceResult` (record existant `{ bool Success, string Message }`, fabriques `Ok(msg)` / `Fail(msg)`) ;
- les **requêtes** (get/list) renvoient directement le DTO ou `PagedResult<T>` (comme `GetFriends` → `List<UserPreview>`).

> `ServiceResult` ne transporte pas de données. Pour une commande qui doit renvoyer l'objet créé (ex : le slug du topic), deux choix : (a) ajouter un record générique `ServiceResult<T>(bool Success, string Message, T? Data)` à `Dtos/ServiceRecord.cs`, ou (b) renvoyer `ServiceResult` et faire relire au controller. **(a) est recommandé** pour ce module — c'est le seul ajout d'infrastructure transverse nécessaire.

- **`ITopicService`** : `Create`, `Update`, `Delete`, `GetBySlug`, `List`, `Publish`, `Pin`, `Lock`, `AcceptAnswer`, `IncrementView`. Gère slug, snippets, tags (upsert), contrôle de rôle selon `Type`.
- **`ICommentService`** : `Create`, `Update`, `Delete` (soft + modération), `ListForTopic`. Refuse si `Topic.IsLocked`.
- **`IReactionService`** : `Toggle` (ajoute ou retire la réaction user/cible/type), `SummaryFor`.
- **`ICategoryService`** (admin) : CRUD catégories + tags.

Règle de rôle dans `TopicService.Create` :

```csharp
if (request.Type == TopicType.Tutorial && Roles.Rank(actorRole) < Roles.Rank(Roles.Modder))
    return ServiceResult.Fail("Seuls les modeurs peuvent publier des tutoriels.");
if (actorRole == Roles.Banned)
    return ServiceResult.Fail("Action non autorisée.");
```

### 5.2 Slugs de topics

`SlugService` actuel vérifie l'unicité **uniquement** sur `Users`. Deux options :

1. **Recommandé** — ajouter une méthode dédiée `GenerateUniqueTopicSlugAsync(title)` qui réutilise `Normalize` (déjà public) et boucle sur `Topics`.
2. Généraliser `GenerateUniqueSlugAsync` en lui passant un `Func<string, Task<bool>>` de test d'existence.

Comportement attendu : `Normalize(title)` → si pris, suffixe aléatoire 4 car. (mêmes constantes que l'existant). Slug topic max 80 car.

### 5.3 Controllers (`API Layer/Controllers/Forum/`)

Mêmes attributs que l'existant : `[ApiController]`, `[Route("api/[controller]")]`, `[RateLimit(n, minutes)]`, `[Authorize]` ciblé. Le `userId`/`role`/`slug` se lisent dans les claims (`JwtService.SlugClaim`, `ClaimTypes.Role`) comme dans `UserController`.

**`TopicController`** — `api/topics`

| Méthode | Route | Auth | RateLimit (indicatif) | Rôle |
|---|---|---|---|---|
| GET | `/api/topics` | public | `120, 1` | — (publiés seulement) |
| GET | `/api/topics/{slug}` | public | `120, 1` | — (incrémente `ViewCount`) |
| POST | `/api/topics` | `[Authorize]` | `10, 1` | USER (question) / MODDER (tuto) |
| PATCH | `/api/topics/{id}` | `[Authorize]` | `20, 1` | auteur ou ADMIN+ |
| DELETE | `/api/topics/{id}` | `[Authorize]` | `10, 1` | auteur ou ADMIN+ |
| POST | `/api/topics/{id}/publish` | `[Authorize]` | `10, 1` | auteur |
| POST | `/api/topics/{id}/pin` | `[Authorize(Roles = AdminPolicy)]` | `20, 1` | ADMIN+ |
| POST | `/api/topics/{id}/lock` | `[Authorize(Roles = AdminPolicy)]` | `20, 1` | ADMIN+ |
| POST | `/api/topics/{id}/accept-answer` | `[Authorize]` | `20, 1` | auteur de la question / MODDER+ |

**`CommentController`** — `api/topics/{topicId}/comments` + `api/comments`

| Méthode | Route | Auth | RateLimit | Rôle |
|---|---|---|---|---|
| GET | `/api/topics/{topicId}/comments` | public | `120, 1` | — |
| POST | `/api/topics/{topicId}/comments` | `[Authorize]` | `20, 1` | USER+ (refus si topic locked) |
| PATCH | `/api/comments/{id}` | `[Authorize]` | `20, 1` | auteur |
| DELETE | `/api/comments/{id}` | `[Authorize]` | `20, 1` | auteur ou MODDER+ |

**`ReactionController`** — `api/reactions`

| Méthode | Route | Auth | RateLimit | Rôle |
|---|---|---|---|---|
| POST | `/api/reactions` | `[Authorize]` | `60, 1` | USER+ (toggle add/remove) |

**`ForumCategoryController`** — `api/forum-categories`

| Méthode | Route | Auth | Rôle |
|---|---|---|---|
| GET | `/api/forum-categories` | public | — |
| POST / PATCH / DELETE | `/api/forum-categories[/{id}]` | `[Authorize(Roles = AdminPolicy)]` | ADMIN+ |

Réponses : conserver le style boilerplate — `Ok(new { message, data })`, `BadRequest(new { message })`, `NotFound(new { message })`, `Conflict(new { message })`.

---

## 6. Markdown, extraits de code et sécurité (XSS)

Le risque principal d'un forum est l'injection de HTML/script via le contenu utilisateur.

- **Stockage** : on stocke le **Markdown brut** (`BodyMarkdown`) et le **code brut** (`CodeSnippet.Code`). Aucune interprétation HTML côté serveur à l'écriture.
- **Rendu** : effectué **côté front Angular** avec un moteur Markdown + sanitization stricte :
  - rendu via `markdown-it` (ou `marked`) **avec `html: false`** (on n'autorise pas le HTML brut inline) ;
  - passage systématique dans **DOMPurify** avant injection (`[innerHTML]`) ;
  - coloration syntaxique des blocs ``` et des `CodeSnippet` via **Prism** ou **highlight.js** ; le code est toujours échappé (`textContent`), jamais rendu comme HTML.
- **Validation serveur** (dans les services, avant `SaveChanges`) :
  - `Title` 3–200 car. ; `BodyMarkdown` ≤ ~50 000 car. ; `Excerpt` ≤ 280 ;
  - `CodeSnippet.Code` ≤ ~50 000 car., `Language` dans une whitelist (`csharp, cpp, lua, python, js, ts, json, xml, glsl, hlsl, bash, plaintext, …`), ≤ 20 snippets par topic ;
  - `Tags` : max 8, normalisés via `SlugService.Normalize`, longueur 2–40 ;
  - rejet si chaîne vide après `Trim`.
- **Liens** : DOMPurify gère `href` ; forcer `rel="nofollow noopener"` et `target="_blank"` sur les liens externes rendus.
- **Images** : si on autorise `![]()`, restreindre aux schémas `https` (et au domaine d'upload propre via `UserUploadService` si on ajoute l'upload d'images de topic plus tard).

> Même si la sanitization est côté client, **ne jamais** renvoyer du HTML pré-rendu depuis l'API : le contrat reste « Markdown in, Markdown out ».

---

## 7. Notifications

Réutiliser `INotificationService.CreateAsync(userId, type, message, link)` (persiste + push SignalR via `NotificationHub`).

| Évènement | Destinataire | type | message | link |
|---|---|---|---|---|
| Nouveau commentaire sur un topic | auteur du topic | `topic_comment` | « Nouveau commentaire sur votre topic » | `/topics/{slug}` |
| Réponse à un commentaire | auteur du commentaire parent | `comment_reply` | « Quelqu'un a répondu à votre commentaire » | `/topics/{slug}#c{id}` |
| Réponse marquée comme solution | auteur du commentaire accepté | `answer_accepted` | « Votre réponse a été acceptée » | `/topics/{slug}#c{id}` |

Ne pas s'auto-notifier (si `actorId == destinataireId`, on saute). Les **réactions ne génèrent pas de notification** par défaut (trop bruyant) — option future agrégée.

---

## 8. Journalisation (audit)

Via `IAuditLogger.LogAsync(action, userId, message)`, sur les mutations, comme l'existant :

`TOPIC_CREATED`, `TOPIC_UPDATED`, `TOPIC_DELETED`, `TOPIC_PUBLISHED`, `TOPIC_PINNED`, `TOPIC_LOCKED`, `ANSWER_ACCEPTED`, `COMMENT_CREATED`, `COMMENT_DELETED_SELF`, `COMMENT_DELETED_BY_MOD`, `CATEGORY_CREATED/UPDATED/DELETED`. Les actions de modération (suppression d'un contenu dont on n'est pas l'auteur) sont **toujours** loggées avec l'auteur cible dans le message.

---

## 9. Enregistrement DI (`Program.cs`)

```csharp
builder.Services.AddScoped<ITopicService, TopicService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<IReactionService, ReactionService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
```

(Rien d'autre à toucher : auth, CORS `AllowAngular`, SignalR, rate limiting sont déjà en place.)

---

## 10. Plan d'implémentation par phases

Chaque phase est livrable et testable indépendamment.

**Phase 0 — Rôle MODDER**
Mettre à jour `Roles.cs` (rang + policies + `IsValid`). Ajouter au besoin un endpoint admin de promotion `USER → MODDER` (réutilise le pattern `UpdateUserRoleRequest` existant). Pas de migration.

**Phase 1 — Topics + Catégories + Snippets**
Entités `Topic`, `Category`, `CodeSnippet`, `Tag`, `TopicTag` ; migration `AddForumSystem` ; `TopicService` (create/update/delete/get/list, slugs, contrôle de rôle par `Type`) ; `CategoryService` ; `TopicController` + `ForumCategoryController` ; DTOs. Seed de quelques catégories.

**Phase 2 — Commentaires**
Entité `Comment` (soft delete, 1 niveau de réponse) ; `CommentService` (refus si locked) ; `CommentController` ; notifications `topic_comment` / `comment_reply`.

**Phase 3 — Réactions**
Entité `Reaction` (table unique + check constraint + index filtrés) ; `ReactionService.Toggle` ; `ReactionController` ; agrégation `ReactionSummary` dans les payloads topic/comment.

**Phase 4 — Modération & résolution**
`Pin`/`Lock` (ADMIN+), suppression de commentaire par MODDER+, `accept-answer` + `AcceptedAnswerId`, notification `answer_accepted`, audit complet.

**Phase 5 — Front Angular**
Services HTTP (`TopicService`, `CommentService`, `ReactionService`), rendu Markdown sécurisé (markdown-it + DOMPurify) + coloration (Prism), composants liste/détail/éditeur de topic, fil de commentaires, barre de réactions. Guards de route selon le rôle (claims).

**Phase 6 — Finitions**
Recherche/tri (`Popular`, `MostCommented`), pagination, compteur de vues, tableau de bord de modération, tests d'intégration.

---

## 11. Points ouverts à trancher plus tard

- **Suppression de compte** : aujourd'hui `User` est supprimé en cascade. Décider si les topics/commentaires d'un compte supprimé sont effacés (cascade actuel) ou anonymisés (passer `AuthorId` nullable + `OnDelete(SetNull)` + libellé « Utilisateur supprimé »). Recommandé pour un forum : anonymiser.
- **Upload d'images dans les topics** : réutiliser `IFileUploadService` (déjà présent) si besoin, avec validation type/taille.
- **Anti-spam** : les `RateLimit` couvrent le gros ; envisager un quota quotidien de création de topics pour les nouveaux comptes non vérifiés (`User.IsVerified`).
- **Recherche plein-texte** : démarrer en `ILIKE` Postgres ; migrer vers `tsvector`/GIN si volume.
- **Réactions agrégées en notification** : « 5 personnes ont réagi à votre topic » (batch quotidien via `BackgroundTaskQueue`).
