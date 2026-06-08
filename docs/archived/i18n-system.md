# Système multilingue (i18n) — Spécification d'implémentation

> 📦 **Archivé** — socle **implémenté** (ngx-translate, switcher, `SupportedLanguages`, `PreferredLanguage`, filtre de langue). ⚠️ La section **§10 « Langue dans l'URL (SEO) » n'est PAS encore implémentée** ; elle est aussi suivie dans `../tutorial-system.md §9` (doc active). Déplacé le 2026-06-08.

> Cible : backend `back-pvzf-modding` (ASP.NET Core, .NET 10, EF Core + PostgreSQL) + front Angular.
> Dépend de / complète : [`forum-system.md`](./forum-system.md) (langue des topics + filtrage).
> Statut : conception. Dernière maj : 2026-06-08.

---

## 1. Objectif

Rendre le site réellement multilingue, à deux niveaux distincts qu'il ne faut pas confondre :

1. **i18n de l'interface (UI)** — boutons, menus, messages. Géré par des **fichiers JSON de clés de traduction** côté front, langue commutable à chaud.
2. **i18n du contenu (topics)** — chaque tutoriel/question est rédigé dans **une** langue ; on **filtre** les topics par langue, le filtre par défaut étant la langue de l'utilisateur.

Exigences explicites :
- **Détecter automatiquement** la langue à la connexion via la requête HTTP (en-tête `Accept-Language`), de façon **robuste** — on doit gérer les variantes régionales selon les navigateurs (`fr-FR`, `fr-CA`, `en-GB`, `zh-CN`…).
- **Stocker** la langue par défaut **sur le profil** de l'utilisateur (celle détectée à l'inscription).
- **Permettre de changer** de langue (switcher) — la préférence est persistée.
- Le **filtre de langue des topics** est pré-réglé sur la langue de l'utilisateur (français pour un FR, anglais pour un EN, etc.).

---

## 2. Langues retenues (recherche communautaire)

PvZ Fusion est un mod **d'origine chinoise** (蓝飘飘fly's Team, diffusé sur Bilibili) ; la communauté internationale est fédérée par un serveur Discord anglophone d'environ **715 000 membres**, et la localisation est portée par le projet communautaire **PVZF-Translation** (The Blooms Community), qui maintient des équipes de traduction par langue. Le classement ci-dessous croise **taille de la base de joueurs** et **activité réelle des équipes de traduction** (équipes actives au moment de la recherche).

| # | Langue | Code (BCP-47) | Justification |
|---|---|---|---|
| 1 | Chinois simplifié | `zh-Hans` | Langue **d'origine** du jeu ; plus grosse base, versions chinoises les plus à jour (3.6.1) |
| 2 | Anglais | `en` | **Lingua franca**, Discord principal (~715k), traduction la plus à jour → langue de **repli** |
| 3 | Espagnol | `es` | Équipe de traduction active et nombreuse ; très large portée mondiale |
| 4 | Français | `fr` | Équipe **active** (équipe FR du projet officiel) |
| 5 | Vietnamien | `vi` | Équipe active ; communauté PvZ historiquement très présente |
| 6 | Japonais | `ja` | Équipe active |
| 7 | Coréen | `ko` | Équipe active |
| 8 | Ukrainien | `uk` | Équipe active |

**Suppléants** (si on étend au-delà de 8, ou en remplacement si une équipe s'éteint) : Roumain (`ro`, actif mais petite base), Portugais brésilien (`pt-BR`), Indonésien (`id`), Russe (`ru`) — équipes historiquement présentes mais actuellement en sommeil.

**Décisions de mapping importantes :**
- Le **chinois traditionnel** (`zh-TW`, `zh-HK`) n'est pas supporté → repli sur `zh-Hans` (ou `en` si on préfère ne pas mélanger). À trancher ; recommandé : `zh-Hans`.
- Toutes les **variantes régionales** d'une langue supportée se replient sur la langue neutre : `fr-CA`/`fr-BE` → `fr`, `en-GB`/`en-US` → `en`, `es-MX`/`es-AR` → `es`.
- **Repli ultime** = `en`.

```csharp
// Infrastructure/Services/Application/I18n/SupportedLanguages.cs
// Registre statique : ajouter une langue = changement de code, PAS de migration.
public static class SupportedLanguages
{
    public const string Default = "en";

    // code -> (nom natif, nom anglais)
    public static readonly IReadOnlyDictionary<string, (string Native, string English)> All = new Dictionary<string, (string, string)>
    {
        ["zh-Hans"] = ("简体中文", "Chinese (Simplified)"),
        ["en"]      = ("English",  "English"),
        ["es"]      = ("Español",  "Spanish"),
        ["fr"]      = ("Français", "French"),
        ["vi"]      = ("Tiếng Việt","Vietnamese"),
        ["ja"]      = ("日本語",    "Japanese"),
        ["ko"]      = ("한국어",    "Korean"),
        ["uk"]      = ("Українська","Ukrainian"),
    };

    public static bool IsSupported(string? code) =>
        !string.IsNullOrEmpty(code) && All.ContainsKey(code);
}
```

---

## 3. Détection robuste de la langue (« on ne peut pas se planter »)

### 3.1 Chaîne de résolution (ordre de priorité)

À chaque requête, la langue effective est résolue dans cet ordre, le premier qui matche gagne :

1. **Préfixe de langue dans l'URL** — `/{lang}/…` (priorité absolue : l'URL est canonique pour le SEO, cf. §10).
2. **Choix explicite** de l'utilisateur — cookie `lang` (ou `?lang=` en query, utile pour les liens partagés).
3. **Préférence du compte** — `User.PreferredLanguage` si l'utilisateur est authentifié (claim JWT, cf. §5).
4. **En-tête `Accept-Language`** de la requête (cas de l'anonyme / première visite, pour décider la **redirection** vers `/{lang}/…`).
5. **Repli** — `SupportedLanguages.Default` (`en`).

### 3.2 Algorithme de matching de `Accept-Language`

L'en-tête arrive sous forme pondérée, ex. `fr-CA,fr;q=0.9,en-US;q=0.8,en;q=0.7`. Algorithme :

1. Parser en couples `(culture, q)`, ignorer `q=0`, trier par `q` décroissant (ordre stable).
2. Pour chaque culture demandée, dans l'ordre :
   - **match exact** sur une langue supportée (`fr` == `fr`) → retenir ;
   - sinon **match neutre** : retirer la région (`fr-CA` → `fr`, `zh-CN` → `zh-Hans` via table d'alias) → retenir si supportée ;
3. Si rien ne matche → `Default`.

```csharp
// Infrastructure/Services/Application/I18n/LanguageResolver.cs
public sealed class LanguageResolver : ILanguageResolver
{
    // Alias région/script -> code supporté. Couvre les pièges navigateurs.
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zh"] = "zh-Hans", ["zh-CN"] = "zh-Hans", ["zh-SG"] = "zh-Hans",
        ["zh-Hans"] = "zh-Hans", ["zh-TW"] = "zh-Hans", ["zh-HK"] = "zh-Hans", // traditionnel -> simplifié
    };

    public string Resolve(string? explicitChoice, string? userPreference, string? acceptLanguageHeader)
    {
        if (SupportedLanguages.IsSupported(explicitChoice)) return explicitChoice!;
        if (SupportedLanguages.IsSupported(userPreference)) return userPreference!;
        return FromAcceptLanguage(acceptLanguageHeader);
    }

    public string FromAcceptLanguage(string? header)
    {
        if (string.IsNullOrWhiteSpace(header)) return SupportedLanguages.Default;

        var ranked = header.Split(',')
            .Select(part =>
            {
                var seg = part.Split(';');
                string culture = seg[0].Trim();
                double q = 1.0;
                if (seg.Length > 1 && seg[1].Trim().StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                    && double.TryParse(seg[1].Trim()[2..], NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                    q = parsed;
                return (culture, q);
            })
            .Where(x => x.q > 0 && !string.IsNullOrEmpty(x.culture))
            .OrderByDescending(x => x.q)
            .ToList();

        // 1) exact / alias direct
        foreach (var (culture, _) in ranked)
        {
            string norm = Normalize(culture);
            if (SupportedLanguages.IsSupported(norm)) return norm;
        }
        // 2) neutre (sans région)
        foreach (var (culture, _) in ranked)
        {
            string neutral = Normalize(culture.Split('-')[0]);
            if (SupportedLanguages.IsSupported(neutral)) return neutral;
        }
        return SupportedLanguages.Default;
    }

    private static string Normalize(string culture) =>
        Aliases.TryGetValue(culture, out var mapped) ? mapped
        : (SupportedLanguages.IsSupported(culture) ? culture : culture.ToLowerInvariant());
}
```

Enregistré `Singleton` (sans état) dans `Program.cs`. Côté front, l'équivalent de `Accept-Language` est `navigator.languages` (tableau ordonné) — même algorithme appliqué au premier chargement anonyme (§6.3).

### 3.3 Intégration ASP.NET Core (optionnel mais recommandé)

Brancher `RequestLocalization` pour que `CultureInfo.CurrentUICulture` reflète la langue résolue (utile si on veut un jour localiser des messages serveur). Provider personnalisé qui réutilise `LanguageResolver` selon la chaîne du §3.1, placé **avant** les providers par défaut.

```csharp
var supported = SupportedLanguages.All.Keys.Select(c => new CultureInfo(c)).ToList();
var locOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(SupportedLanguages.Default),
    SupportedCultures = supported,
    SupportedUICultures = supported,
};
locOptions.RequestCultureProviders.Insert(0, new CustomLanguageProvider()); // cookie -> claim -> Accept-Language
app.UseRequestLocalization(locOptions); // avant UseAuthorization / MapControllers
```

> Le serveur ne **traduit pas** l'UI (c'est le rôle des JSON front). `RequestLocalization` sert surtout à exposer la langue résolue de manière cohérente et à d'éventuels e-mails localisés plus tard.

---

## 4. Modèle de données

### 4.1 `User.PreferredLanguage`

Ajout d'une colonne au profil. Renseignée **à l'inscription** avec la langue détectée depuis `Accept-Language`, modifiable ensuite.

```csharp
// Domain/Entities/Users/User.cs  (ajout)
[Required, MaxLength(10)]
public string PreferredLanguage { get; set; } = "en";
```

### 4.2 `Topic.Language`

Chaque topic déclare sa langue (cf. forum-system §3.3). Requise à la création, par défaut = `PreferredLanguage` de l'auteur.

```csharp
// Domain/Entities/Forum/Topic.cs  (ajout)
[Required, MaxLength(10)]
public required string Language { get; set; }
```

Index de filtrage (remplace celui proposé dans forum-system §3.8) :

```csharp
modelBuilder.Entity<Topic>()
    .HasIndex(t => new { t.Language, t.Status, t.Type, t.CreatedAt });
```

### 4.3 (Optionnel) Groupes de traduction de tutoriels

Pour relier les versions traduites d'un même tutoriel (« voir ce tuto en FR / EN / ES »). Recommandé à terme vu le public multilingue.

```csharp
public Guid? TranslationGroupId { get; set; }  // partagé entre versions d'un même tuto
```

Tous les topics partageant un `TranslationGroupId` sont des traductions les uns des autres ; le front propose un sélecteur de langue sur la page du tuto. À mettre en Phase D.

### 4.4 Migration

```bash
dotnet ef migrations add AddI18nLanguageFields   # User.PreferredLanguage + Topic.Language (+ index)
dotnet ef database update
```

Backfill : `UPDATE "Users" SET "PreferredLanguage" = 'en' WHERE ...` (déjà couvert par la valeur par défaut). Pour les topics existants éventuels, fixer `'en'` ou la langue connue.

---

## 5. Backend — API

### 5.1 Détection à l'inscription et au login

Dans `AuthController` (register/login), lire l'en-tête et résoudre :

```csharp
string detected = _languageResolver.FromAcceptLanguage(
    Request.Headers.AcceptLanguage.ToString());

// register : persister sur le nouveau compte
user.PreferredLanguage = detected;

// login : si le compte n'a pas encore de préférence explicite, on peut la compléter (optionnel)
```

### 5.2 Claim JWT `lang`

Ajouter la langue dans le token (à côté du `slug`) pour que le front la connaisse immédiatement et que `LanguageResolver` (étape 2 de la chaîne) fonctionne sans aller en base. Dans `JwtService` : nouvelle constante `LangClaim = "lang"` + ajout du claim à l'émission. Le claim est rafraîchi au prochain refresh-token après changement de langue (latence ≤ durée de vie de l'access_token, ~5 min) — acceptable.

### 5.3 Endpoints

| Méthode | Route | Auth | RateLimit | Rôle | Rôle fonctionnel |
|---|---|---|---|---|---|
| GET | `/api/i18n/languages` | public | `120, 1` | — | Liste des langues supportées (code, natif, anglais) pour le switcher |
| GET | `/api/i18n/detect` | public | `120, 1` | — | Renvoie la langue résolue pour la requête courante (utile au tout 1er chargement) |
| PATCH | `/api/user/language` | `[Authorize]` | `30, 1` | USER+ | Change `PreferredLanguage` |

`GetMe` (existant) renvoie désormais aussi `preferredLanguage`.

```csharp
// PATCH /api/user/language  — calqué sur PatchVisibility de UserController
public record UpdateLanguageRequest(string Language);

[RateLimit(30, 1)]
[Authorize]
[HttpPatch("language")]
public async Task<IActionResult> PatchLanguage([FromBody] UpdateLanguageRequest request)
{
    string code = (request.Language ?? "").Trim();
    if (!SupportedLanguages.IsSupported(code))
        return BadRequest(new { message = "Langue non supportée." });

    string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
    var user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug);
    if (user == null) return NotFound(new { message = "Utilisateur introuvable" });

    user.PreferredLanguage = code;
    await _context.SaveChangesAsync();

    await _auditLogger.LogAsync("USER_LANGUAGE_UPDATED", user.Id, $"User {user.Email} -> {code}");
    return Ok(new { message = "Langue mise à jour.", language = code });
}
```

### 5.4 Filtrage des topics par langue (intègre forum-system §4–5)

- `TopicQuery` reçoit `Language` (string?, nullable) **et** un drapeau `AllLanguages` (bool, défaut `false`).
- Si `Language` est absent : le service applique **par défaut la langue de l'appelant** — `PreferredLanguage` (claim) pour un connecté, sinon langue résolue depuis `Accept-Language`.
- `AllLanguages=true` désactive le filtre (vue « toutes langues »).
- Validation : si `Language` fourni hors whitelist → 400.

```csharp
// TopicService.List : détermination de la langue de filtrage
string filterLang = query.AllLanguages ? null
    : (SupportedLanguages.IsSupported(query.Language) ? query.Language
       : callerLanguage);   // claim lang, sinon Accept-Language résolu
```

À la **création** d'un topic : `Language` = valeur fournie si supportée, sinon `PreferredLanguage` de l'auteur. Jamais null.

### 5.5 Validation transverse

- `PreferredLanguage` et `Topic.Language` **doivent** appartenir à `SupportedLanguages.All` — vérifié en service avant `SaveChanges`.
- Normaliser systématiquement via `LanguageResolver`/alias avant comparaison (éviter `FR` vs `fr`, `zh-CN` vs `zh-Hans`).

---

## 6. Front Angular — i18n de l'interface

### 6.1 Librairie

**`@ngx-translate/core`** (chargement de fichiers JSON à l'exécution + commutation à chaud), via `@ngx-translate/http-loader`. Alternative équivalente : **Transloco**. On écarte le `$localize` natif d'Angular : il est orienté build-time (un bundle par langue), peu adapté au **changement de langue à chaud** demandé ici.

### 6.2 Fichiers JSON de clés

Un fichier par langue dans `src/assets/i18n/` :

```
src/assets/i18n/
├── en.json
├── fr.json
├── es.json
├── zh-Hans.json
├── vi.json
├── ja.json
├── ko.json
└── uk.json
```

Clés **namespacées par domaine** (jamais de texte en dur dans les templates) :

```jsonc
// fr.json
{
  "common":  { "save": "Enregistrer", "cancel": "Annuler", "loading": "Chargement…" },
  "auth":    { "login": "Connexion", "logout": "Déconnexion", "email": "Adresse e-mail" },
  "forum": {
    "newTopic": "Nouveau sujet",
    "tutorial": "Tutoriel",
    "question": "Question",
    "reply": "Répondre",
    "languageFilter": "Langue",
    "allLanguages": "Toutes les langues"
  },
  "categories": { "plants": "Plantes", "textures": "Textures", "scripting": "Scripting" }
}
```

- `en.json` est la **référence** (clés complètes). Les autres peuvent être incomplètes → fallback automatique sur `en` (ngx-translate `useDefaultLang`).
- Pluriels / variables via l'interpolation ngx-translate (`{{count}}`) ; pour des règles de pluriel complexes, `ngx-translate-messageformat-compiler`.
- Les **noms de catégories** (taxonomie fixe) passent par des **clés** (`categories.*`). Les **noms de tags** et le **contenu des topics** restent du texte libre (pas traduits automatiquement).

### 6.3 Résolution de la langue au démarrage (`APP_INITIALIZER`)

Même chaîne de priorité que le backend, côté client :

1. Utilisateur connecté → `preferredLanguage` (du `/me` ou claim `lang`).
2. Sinon `localStorage['lang']` (dernier choix explicite).
3. Sinon `navigator.languages` passées dans le même algorithme de matching qu'en §3.2 (équivalent navigateur d'`Accept-Language`).
4. Sinon `GET /api/i18n/detect` (le serveur tranche via l'en-tête réel) — filet de sécurité.
5. Repli `en`.

```ts
// Pseudo : pickLanguage()
const supported = ['zh-Hans','en','es','fr','vi','ja','ko','uk'];
function matchNavigator(): string {
  for (const c of navigator.languages ?? [navigator.language]) {
    const norm = normalizeAlias(c);          // zh-CN -> zh-Hans, fr-CA -> fr ...
    if (supported.includes(norm)) return norm;
    const neutral = normalizeAlias(c.split('-')[0]);
    if (supported.includes(neutral)) return neutral;
  }
  return 'en';
}
```

### 6.4 Switcher de langue

Composant dropdown alimenté par `GET /api/i18n/languages` (affiche le **nom natif**). Au choix :

1. `translate.use(code)` (bascule l'UI immédiatement) ;
2. `localStorage['lang'] = code` ;
3. si connecté → `PATCH /api/user/language` (persistance compte) ;
4. (optionnel) réappliquer le **filtre de langue** des topics sur la nouvelle langue.

### 6.5 Filtre de langue des topics (UI)

- Sélecteur « Langue » sur la liste des topics, **pré-réglé** sur la langue de l'utilisateur + option « Toutes les langues ».
- À la création d'un topic : champ « Langue du contenu », **pré-rempli** avec la langue de l'utilisateur, modifiable (un FR peut écrire un tuto en EN).
- Persister le dernier filtre choisi (localStorage), comme les autres préférences de liste.

---

## 7. Journalisation & sécurité

- Audit : `USER_LANGUAGE_UPDATED` (déjà ci-dessus). La détection à l'inscription peut être tracée dans `USER_REGISTERED` (message enrichi de la langue détectée).
- Toujours **valider contre la whitelist** côté serveur (ne jamais faire confiance au `lang` envoyé par le client) : empêche d'injecter un code arbitraire en base ou dans un nom de fichier JSON.
- Les codes de langue ne servent **jamais** directement à construire un chemin de fichier serveur sans passer par `SupportedLanguages.IsSupported` (évite tout path traversal du type `../`).

---

## 8. Plan d'implémentation par phases

**Phase A — Socle backend de détection**
`SupportedLanguages` + `ILanguageResolver`/`LanguageResolver` (+ tests unitaires de matching : `fr-CA`→`fr`, `zh-CN`→`zh-Hans`, q-values, en-tête vide). `RequestLocalization`. DI dans `Program.cs`.

**Phase B — Profil & préférence**
Migration `AddI18nLanguageFields` (`User.PreferredLanguage`). Détection à l'inscription/login dans `AuthController`. Claim `lang` dans `JwtService`. Endpoints `GET /api/i18n/languages`, `GET /api/i18n/detect`, `PATCH /api/user/language`. `GetMe` renvoie `preferredLanguage`.

**Phase C — UI multilingue (front)**
Installer `@ngx-translate/core` + http-loader. Créer les 8 JSON (en complet, autres au fil de l'eau). `APP_INITIALIZER` de résolution (§6.3). Composant switcher (§6.4). Remplacer progressivement tous les textes en dur par des clés.

**Phase D — Contenu multilingue (topics)**
`Topic.Language` (migration, déjà incluse en Phase B si on regroupe). Création de topic avec langue par défaut = préférence auteur. Filtre `Language` + `AllLanguages` dans `TopicQuery`/`TopicService`. UI : sélecteur de langue de liste pré-réglé + champ langue à la création. (Optionnel) `TranslationGroupId` pour relier les versions traduites d'un tuto.

**Phase E — Finitions**
Traduction des noms de catégories (clés `categories.*`). Pluriels (messageformat). E-mails transactionnels localisés (réutilise `EmailFormateur` + langue du destinataire). Complétion des JSON par langue avec l'aide des équipes de traduction.

---

## 9. Points ouverts à trancher

- **Chinois traditionnel** (`zh-TW`/`zh-HK`) : repli sur `zh-Hans` (proposé) ou sur `en` ? Affecte la table d'alias.
- **Login** : doit-on écraser `PreferredLanguage` avec l'`Accept-Language` à chaque connexion, ou ne le fixer qu'à l'inscription et laisser l'utilisateur maître ensuite ? Recommandé : **fixer à l'inscription uniquement**, puis seul le switcher modifie.
- **Topics sans correspondance dans la langue de l'utilisateur** : afficher un bandeau « aucun sujet en {langue}, voici ceux en anglais » plutôt qu'une liste vide.
- ~~**SEO / URLs** : préfixer les routes publiques par la langue ?~~ → **Tranché : oui** (cf. §10).

---

## 10. Langue dans l'URL (SEO) — décision ⚠️ NON IMPLÉMENTÉ

> Cette section décrit une décision **pas encore implémentée**. Travail également référencé dans `../tutorial-system.md §9` (doc active).

**Les URLs publiques sont préfixées par la langue**, car le contenu (topics, tutoriels) **doit être indexé par langue** par les moteurs de recherche.

- **Schéma** : `/{lang}/forum/…`, `/{lang}/tutorial/…`, avec `lang ∈ {zh-Hans, en, es, fr, vi, ja, ko, uk}`. Les routes **API** restent sous `/api/…` (non préfixées) ; seules les **URLs front visibles** portent la langue.
- **Routage Angular** : une route parent `:lang` valide la langue (sinon redirection vers la langue résolue), configure `@ngx-translate` (`use(lang)`) et le **filtre de contenu** par langue. Option clé-en-main : `@gilsdav/ngx-translate-router` (LocalizeRouter). Le préfixe URL devient la **priorité n°1** de la chaîne de résolution (§3.1).
- **Balises SEO** (rendues en SSR, déjà en place) :
  - `<link rel="alternate" hreflang="{lang}" href="…">` pour **chaque** langue d'une même page + `hreflang="x-default"` ;
  - `<link rel="canonical">` pointant l'URL localisée courante ;
  - `<html lang="{lang}">` mis à jour dynamiquement ;
  - **`sitemap.xml` par langue** : le `sitemap.service.ts` existant émet une entrée par couple page × langue, avec les `hreflang` associés.
- **Redirections** : `/` (sans préfixe) → `/{langRésolue}/…` (résolution §3.1, étapes 2→5) ; une URL dans une langue **sans contenu** → afficher un bandeau « pas encore traduit, voici la version EN » plutôt qu'une page vide (et ne pas émettre de `hreflang` vers une page inexistante).
- **Contenu** : le préfixe pilote le filtre `Language` des listes (un `/fr/forum` ne montre que les sujets FR ; idem cursus tutoriel). `Topic.Language` / `Module.Language` + `TranslationGroupId` (versions traduites) déjà prévus.
- **Cohérence préférence ↔ URL** : changer de langue via le switcher **navigue** vers l'URL équivalente dans la nouvelle langue (et persiste la préférence), plutôt que de muter l'UI sans changer l'URL — sinon l'URL et la langue affichée divergent (mauvais pour le SEO et le partage).
