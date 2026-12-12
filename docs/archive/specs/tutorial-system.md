# Système Tutoriel — Spécification complète (cursus, blocs préconçus, i18n)

> Cible : `back-pvzf-modding` (ASP.NET Core, EF Core + PostgreSQL) + `front-pvzf-modding` (Angular 20, signals, `@angular/cdk`, `@ngx-translate`).
> Source de vérité du **module Tutoriel**. Remplace la note conceptuelle initiale et consolide : [`forum-tutorial-fixes-v2.md`](../correctifs/forum-tutorial-fixes-v2.md) (blocs), [`i18n-system.md`](i18n-system.md) (langue), [`charte-graphique.md`](../design/charte-graphique.md) (DA), [`assets-a-generer.md`](../design/assets-a-generer.md) (assets).
> Statut : conception (MVP → cible). Dernière maj : 2026-06-08.

---

## 1. Objectif & facteur différenciant

La section **Tutoriel** est le **cœur pédagogique** du site : un cursus officiel, structuré, écrit par les modeurs. Ce qui doit la rendre **unique**, ce n'est pas « du Markdown de plus », c'est une **bibliothèque de blocs préconçus** que l'auteur assemble et réutilise **à foison** — blocs astuce, danger, idée, objectifs, étapes, code, vidéo… chacun habillé de la DA *PvZ Fusion* (mascotte, icônes, couleurs). L'auteur **compose** un mini-cours comme on empile des sachets de graines, plutôt que de mettre en page à la main.

Trois principes :

1. **Composition par blocs** — un mini-cours = une **suite ordonnée de blocs** réarrangeables en drag-and-drop.
2. **Blocs préconçus réutilisables** — une **palette** de blocs sémantiques prêts à l'emploi (cf. §5), tout en gardant **le Markdown classique** comme corps de chaque bloc.
3. **DA cohérente** — chaque type de bloc porte une **mascotte/icône** et une couleur de la charte ; le rendu est immédiatement reconnaissable et lisible.

---

## 2. Navigation

**Décision : « Tutoriel » passe AVANT « Forum »** dans la barre de navigation (le tutoriel est la vitrine du site ; le forum est l'espace communautaire secondaire).

À corriger dans `front-pvzf-modding/src/app/components/misc/nav-bar/nav-bar.component.html` :

- **Desktop** (`nav-desktop > ul.nav-menu`) : aujourd'hui l'ordre est `Accueil · Forum · Tutoriel` → le passer à **`Accueil · Tutoriel · Forum`** (inverser les deux `<li>`).
- **Mobile (drawer)** : le lien **Tutoriel est actuellement absent** du `drawer-nav` → **l'ajouter**, et avant le lien Forum, pour rester cohérent.
- Clés i18n déjà présentes (`nav.tutorial`, `nav.forum`).
- Routes : préfixées par la langue pour le SEO (cf. §9) → `…/tutorial`, `…/forum`.

---

## 3. Rôle MODDER (rappel)

Écriture/contribution réservées à **MODDER+**, rôle attribué **par un administrateur** (`PATCH /api/admin/{email}/role` assoupli en `AdminPolicy` + garde `CanActOn`, cf. la version détaillée plus bas dans l'historique de cette doc et `forum-system.md §2`). Rang : `BANNED(0) < USER(1) < MODDER(2) < ADMIN(3) < SUPER_ADMIN(4)`.

| Action Tutoriel | USER | MODDER | ADMIN+ |
|---|:--:|:--:|:--:|
| Lire modules / mini-cours **publiés** | OK public | OK | OK |
| Voir les brouillons | NON | OK | OK |
| Créer/éditer module & mini-cours, **gérer les blocs**, réordonner, publier | NON | OK | OK |
| **Supprimer** un module / mini-cours | NON | NON | OK |

---

## 4. Hiérarchie

```
Cursus global (implicite, par langue)
└── Module (ordonné)                 « 1. Prise en main », « 2. Scripting Lua »
    └── Lesson / Mini-cours (ordonné) « 1.1 Installer l'environnement »
        └── ContentBlock[] (ordonnés) ← blocs Markdown / Code / Vidéo / préconçus
```

`Module` et `Lesson` existent déjà (entités, services, contrôleurs, composants `curriculum` / `lesson-detail` / `lesson-editor` / `module-editor`). **L'évolution majeure** de cette doc : remplacer le champ unique `Lesson.BodyMarkdown` par une **collection de `ContentBlock`**.

---

## 5. Contenu en blocs — le système préconçu

### 5.1 Types de blocs

Trois **types techniques** ; les blocs « préconçus » sont des blocs **Markdown** porteurs d'une **variante** (callout) qui choisit l'habillage. Le corps reste du **Markdown classique** dans tous les cas.

| Type | Rôle | Champs |
|---|---|---|
| `markdown` | Prose libre **ou** bloc préconçu (callout) selon `Variant` | `Markdown`, `Variant?`, `Heading?` |
| `code` | Extrait de code structuré (réutilise le rendu du forum) | `Language`, `FileName?`, `Code` |
| `video` | Vidéo intégrée (provider sûr) | `VideoUrl`, `VideoProvider`, `VideoTitle?` |

### 5.2 Catalogue des blocs préconçus (la palette de l'auteur)

Chaque variante = une mascotte/icône PvZ + une couleur de la charte + un gabarit de départ. OK = asset déjà présent dans `public/assets/pvzf/` ; Nouveau = à générer (cf. `assets-a-generer.md`).

| `Variant` | Nom UI | Mascotte / icône | Couleur (token charte) | Usage |
|---|---|---|---|---|
| *(aucune)* | Texte | — | `--ink` / `--parchment` | Prose Markdown normale |
| `objective` | Objectifs | `panneau.png` OK | `--leaf` | « Ce que tu vas apprendre » (début de cours) |
| `prerequisites` | Prérequis | `silver-lock.png` OK | `--leaf-deep` | À avoir avant de commencer |
| `steps` | Étapes | `arrow.png` OK | `--sun` | Marche à suivre numérotée |
| `tip` | Astuce / Pro-tip | `mascotte-protips.png` OK | `--gold-fusion` sur `--sun-glow` | Conseil de pro, raccourci |
| `idea` | Idée | `mascotte-thinking.png` OK | `--sun` | Piste, alternative à explorer |
| `note` | Note / Info | `book.png` OK | `--parchment-deep` | Info de référence, aparté |
| `warning` | Attention | `mascotte-warning.png` OK | `--sun-deep` | Point de vigilance |
| `danger` | Piège / Erreur | `goodzombies.png` OK (ou mascotte « error » Nouveau) | `--danger` | Erreur fréquente — « don't let the zombies eat your brains » |
| `example` | Exemple | `bubble.png` OK | `--cream` | Cas concret illustré |
| `lore` | Almanach / Anecdote | `parchemin.png` OK (police `Caveat`) | `--parchment` | Anecdote lore PvZ, citation |
| `success` | Récap / Bravo | `gold-badge.png` OK (+ mascotte « cheer » Nouveau) | `--leaf-bright` | Récapitulatif, « Fused! On to the next one. » |

> **Assets à générer (Nouveau)** : variantes de mascotte « réussite/cheer » et « erreur/inquiète » (déjà prévues en `assets-a-generer.md` #7, expressions). En attendant, replis sur `gold-badge.png` et `goodzombies.png`.

> **Extensibilité** : `Variant` est stocké en **chaîne** validée contre un **catalogue** (`CalloutVariants`) côté back, **miroir** côté front (palette + mapping icône). Ajouter une variante = enrichir le catalogue (front+back), **sans migration**.

### 5.3 Rendu d'un bloc préconçu

Un callout = encart contouré (charte §7.1) : pastille ronde avec la mascotte/icône à gauche, `Heading` optionnel en titre, corps Markdown sanitizé en dessous, liseré + fond à la couleur de la variante. Le `success`/`tip` peuvent afficher la **mascotte pleine** (≈64–96px) plutôt qu'une simple icône, pour le côté vivant.

---

## 6. Modèle de données

Nouveau `Domain/Entities/Tutorial/ContentBlock.cs`.

```csharp
public enum BlockType { Markdown, Code, Video }

public class ContentBlock
{
    [Key] public int Id { get; set; }

    public int    LessonId { get; set; }
    public Lesson Lesson   { get; set; } = null!;

    [Required] public int Order { get; set; }
    [Required] public BlockType Type { get; set; }

    // markdown / callout
    public string?  Markdown { get; set; }
    [MaxLength(24)]  public string? Variant { get; set; }   // null = prose ; sinon catalogue callout
    [MaxLength(160)] public string? Heading { get; set; }

    // code
    [MaxLength(30)]  public string? Language { get; set; }
    [MaxLength(120)] public string? FileName { get; set; }
    public string?  Code { get; set; }

    // video
    [MaxLength(500)] public string? VideoUrl      { get; set; }
    [MaxLength(20)]  public string? VideoProvider { get; set; }  // "youtube" | "vimeo"
    [MaxLength(160)] public string? VideoTitle    { get; set; }
}
```

**EF (`AppDbContext`)** : `DbSet<ContentBlock>` ; FK `LessonId` **cascade** ; `Type` en `snake_case` (`SnakeCaseLowerEnumConverter<BlockType>`) ; index `(LessonId, Order)`.

**Migration `AddLessonContentBlocks`** :
1. créer la table ;
2. **transférer** l'existant : pour chaque `Lesson` avec `BodyMarkdown` non vide → un `ContentBlock { Type=markdown, Order=0, Markdown=BodyMarkdown }` ;
3. `Lesson.BodyMarkdown` devient **déprécié** (gardé en lecture pour compat, retiré dans une 2ᵉ migration une fois la donnée transférée et le front basculé).

`Lesson.ReadingMinutes` se recalcule à partir de la concaténation des blocs `markdown`/`code`.

---

## 7. DTOs (`API Layer/Dtos/Tutorial/`)

```csharp
public record ContentBlockDto(
    int Id, int Order, BlockType Type,
    string? Markdown, string? Variant, string? Heading,
    string? Language, string? FileName, string? Code,
    string? VideoUrl, string? VideoProvider, string? VideoTitle);

public record ContentBlockInput(
    int Order, BlockType Type,
    string? Markdown, string? Variant, string? Heading,
    string? Language, string? FileName, string? Code,
    string? VideoUrl, string? VideoTitle);   // provider dérivé/validé serveur

// LessonDetail gagne : IReadOnlyList<ContentBlockDto> Blocks (remplace BodyMarkdown)
// UpdateLessonRequest / CreateLessonRequest gagnent : IReadOnlyList<ContentBlockInput> Blocks
```

Front (`tutorial.model.ts`) : ajouter `ContentBlock` (+ `blocks` sur `LessonDetail`, `CreateLessonRequest`, `UpdateLessonRequest`), et une constante **`CALLOUT_VARIANTS`** (variante → libellé i18n + chemin d'icône) miroir du catalogue back.

---

## 8. Services & endpoints

`LessonService` / `LessonController` existants, étendus :

- **Sauvegarde atomique des blocs** (calque le pattern des snippets de `TopicService`) : `Create`/`Update` reçoivent la **liste ordonnée complète** de `Blocks` ; le service `RemoveRange` les anciens et reconstruit dans une transaction. Le drag-and-drop n'a qu'à renvoyer le nouvel ordre au `save`.
- **Validation par bloc** :
  - `markdown` : corps non vide (≤ ~50 000 car.) ; `Variant` ∈ `CalloutVariants` (ou null) ;
  - `code` : `Language` ∈ whitelist (alignée sur `TopicService.AllowedLanguages` **et** les grammaires Prism importées par `MarkdownService`) ; code non vide ;
  - `video` : `VideoUrl` parsable et **provider en allowlist** (YouTube/Vimeo) → `VideoProvider` + ID extraits côté serveur ;
  - nb de blocs raisonnable (ex. ≤ 100).
- **Réordonnancement** : couvert par la sauvegarde atomique ; endpoint granulaire `POST /api/tutorial/lessons/{id}/blocks/reorder` optionnel.

Endpoints inchangés par ailleurs (cf. tableau ci-dessous), lecture publique limitée à `Published` (sauf MODDER+ avec `?includeDrafts=true`), filtrage par langue (cf. §9).

| Méthode | Route | Rôle |
|---|---|---|
| GET | `/{lang}/api?…` → `api/tutorial/modules` (liste, cursus publié) | public |
| GET | `api/tutorial/modules/{slug}` (module + mini-cours) | public |
| GET | `api/tutorial/lessons/{slug}` (mini-cours + **blocks** + prev/next) | public |
| POST/PATCH | `api/tutorial/modules[/{id}]`, `api/tutorial/modules/{id}/lessons`, `api/tutorial/lessons/{id}` | MODDER+ |
| POST | `…/reorder` (modules, lessons, blocks) | MODDER+ |
| DELETE | `api/tutorial/modules/{id}`, `api/tutorial/lessons/{id}` | ADMIN+ |

> Les routes **API** restent sous `/api/...` ; c'est le **routage front (URLs visibles)** qui est préfixé par la langue (§9).

---

## 9. i18n & langue dans l'URL (SEO) — décision

**Décision (était un point ouvert) : les URLs publiques sont préfixées par la langue**, car le contenu doit être **indexé** par langue.

- Schéma : `/{lang}/tutorial/...`, `/{lang}/tutorial/lecon/{slug}`, `/{lang}/forum/...` avec `lang ∈ {zh-Hans,en,es,fr,vi,ja,ko,uk}`.
- **Routage Angular** : segment `:lang` en tête (route parent qui valide la langue et configure `@ngx-translate` + filtre de contenu), ou `LocalizeRouter`. La langue de l'URL devient la **priorité n°1** de la chaîne de résolution (`i18n-system.md §3.1`), avant le cookie/compte/`Accept-Language`.
- **SEO** :
  - balises **`<link rel="alternate" hreflang="…">`** pour chaque langue d'une même page (+ `x-default`), et **`<link rel="canonical">`** par URL localisée ;
  - **`<html lang="…">`** mis à jour dynamiquement ;
  - **sitemap.xml par langue** (le `sitemap.service.ts` existant doit émettre une entrée par couple page×langue, avec les `hreflang`) ;
  - SSR déjà en place → le HTML localisé est servi au crawler.
- **Contenu** : la langue de l'URL pilote le **filtre des modules/mini-cours** (un `/fr/tutorial` ne liste que le cursus FR). `Module.Language` + `TranslationGroupId` (versions traduites) déjà prévus.
- **Redirections** : `/` (sans langue) → redirige vers la langue résolue ; une URL dans une langue sans contenu → bandeau « pas encore traduit, voici la version EN » plutôt que page vide.

> À répercuter dans `i18n-system.md` (chaîne de résolution + section SEO) — fait dans la mise à jour associée.

---

## 10. Éditeur de mini-cours (palette + drag-and-drop)

`lesson-editor`, refondu autour des blocs :

- **Palette de blocs** (le différenciateur) : barre/menu listant **tous les blocs préconçus** (§5.2) avec leur mascotte/icône ; un clic insère le bloc pré-rempli (gabarit + variante). Regroupée par familles (Structure : objectifs/prérequis/étapes · Pédagogie : astuce/idée/note/exemple · Alerte : attention/danger · Média : code/vidéo · Lore).
- **Liste de blocs réordonnable** : `@angular/cdk/drag-drop` (déjà installé) — `cdkDropList` + `cdkDrag`, poignée `cdkDragHandle` (icône `cursor`/`arrow`). En plus du glisser-déposer, **boutons Monter/Descendre** par bloc (`aria-label`) et région `aria-live` annonçant « Bloc déplacé en position N » (le DnD souris seul n'est pas accessible).
- **Édition par bloc** selon le type :
  - markdown/callout → réutiliser le composant partagé **`markdown-editor`** (barre d'outils + Écrire/Aperçu) + sélecteur de **variante** + champ `Heading` ;
  - code → mêmes champs que les snippets du forum ;
  - vidéo → champ URL + aperçu de l'embed.
- **Aperçu live** du mini-cours complet (rendu réel des callouts).
- Actions : brouillon/publier, durée de lecture auto, langue (héritée du module).

> Le **même DnD** s'applique aux extraits de code (le forum a déjà `CodeSnippet.Order`). Le composant de liste réordonnable peut être mutualisé.

---

## 11. Rendu & sécurité

- **Markdown** : `MarkdownService` (markdown-it `html:false` + DOMPurify + Prism) — **réutilisé** pour le corps de chaque bloc markdown/callout. Contrat « Markdown in / HTML sûr out ». (!) Dépend du correctif build en cours (`forum-tutorial-fixes-v2.md §1` — guillemets typographiques).
- **Callouts** : la **variante** ne vient jamais du contenu utilisateur libre → validée contre `CalloutVariants`. L'icône est choisie par la variante (pas d'URL d'image arbitraire).
- **Vidéo** : **allowlist** stricte de providers ; construire l'URL d'embed canonique (`youtube-nocookie.com/embed/{id}`, `player.vimeo.com/video/{id}`) ; `<iframe>` `title` obligatoire, `loading="lazy"`, `allowfullscreen`, sandbox. Aucun iframe arbitraire.
- **Code** : code brut échappé/colorisé par Prism, jamais interprété.

---

## 12. Accessibilité

- Callouts : le **sens** ne repose pas sur la seule couleur → mascotte/icône **+ libellé** de variante (ex. « Attention », « Piège »). `role` adapté (`note`/`complementary`), icône `alt=""` décorative.
- Éditeur : palette navigable au clavier, DnD doublé de boutons Monter/Descendre, focus visible, annonces `aria-live`.
- Lecture : structure de titres cohérente, fil d'Ariane, navigation Précédent/Suivant, colonne ≤ 760px (charte §8.2).
- Vidéo : `title` d'iframe, contrôles natifs. Respect `prefers-reduced-motion` (mascottes animées discrètes).
- Contraste AA sur chaque couleur de callout (texte `--ink` sur fonds clairs ; jamais texte clair sur clair).

---

## 13. Plan d'implémentation par phases

**Phase 0** — Nav : Tutoriel avant Forum (desktop) + ajout du lien Tutoriel au drawer mobile.
**Phase 1 (MVP blocs)** — `ContentBlock` (modèle + migration + transfert `BodyMarkdown`) ; `LessonService`/DTO avec `Blocks` ; rendu des blocs en lecture (`lesson-detail`) ; éditeur avec types markdown/code/vidéo + DnD.
**Phase 2 (blocs préconçus)** — catalogue `CalloutVariants` (back+front), palette dans l'éditeur, rendu habillé (mascottes/icônes/couleurs), gabarits de départ.
**Phase 3 (i18n URL/SEO)** — routes `/{lang}/…`, priorité URL dans la résolution, `hreflang`/`canonical`/`<html lang>`, sitemap par langue, redirections.
**Phase 4 (enrichissements)** — `TranslationGroupId` UI (versions traduites), suivi de progression (Argent→Or), « Discuter de ce cours » → topic forum, médias (images via `IFileUploadService`), assets mascotte Nouveau.

---

## 14. Points ouverts

- **Variantes en dur vs configurables** : on démarre avec le catalogue figé §5.2 (front+back) ; une table `CalloutCatalog` n'est utile que si on veut des variantes éditables sans déploiement — repoussé.
- **Un seul cursus vs plusieurs** : cursus global pour l'instant ; ajouter `Track` au-dessus des modules si besoin (les modules gagnent `TrackId?`).
- **Suppression de compte auteur** : harmoniser avec le forum — recommandé d'anonymiser (`AuthorId` nullable + `SetNull`) pour ne jamais perdre de contenu de référence.
- **Blocs côté forum** : pour l'instant le système de blocs est réservé aux mini-cours ; le forum garde Markdown + snippets (à rediscuter si on veut unifier).
