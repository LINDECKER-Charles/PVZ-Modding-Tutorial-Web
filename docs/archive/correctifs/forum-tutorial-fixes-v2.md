# Corrections v2 — Build cassé (Markdown & réactions), remontée des topics, mini-cours en blocs

> Cible : `front-pvzf-modding` (Angular 20, standalone, signals, `@angular/cdk` déjà présent) + `back-pvzf-modding`.
> Complète : [`forum-ux-fixes.md`](forum-ux-fixes.md), [`tutorial-system.md`](../specs/tutorial-system.md), [`charte-graphique.md`](../design/charte-graphique.md).
> Statut : correctif urgent + évolutions. Dernière maj : 2026-06-08.

---

## 0. TL;DR — un seul bug met tout par terre

Le Markdown **et** les réactions « ne fonctionnent plus du tout » parce que **le build Angular ne compile plus** : plusieurs fichiers `.ts` contiennent des **guillemets typographiques** `‘ ’` (U+2018/U+2019) à la place des apostrophes droites `'`. Une seule erreur de syntaxe fait échouer `ng build` → **toute l'app tombe**. À corriger **en premier** ; le reste (rendu Markdown, coloration) est déjà correctement câblé et reviendra tout seul.

Ordre de bataille :

1. [rouge] **Réparer les guillemets typographiques** (§1) → le build repasse.
2. OK **Vérifier** le rendu Markdown (§2) — pipeline et CSS déjà OK.
3. Feature **Réactions + remontée des topics** (§3).
4. Feature **Mini-cours en blocs drag-and-drop** (markdown / code / vidéo) (§4).

---

## 1. Correctif critique — guillemets typographiques cassent le build

### 1.1 Diagnostic (cause racine)

`markdown-editor.ts` utilise des apostrophes courbes comme délimiteurs de chaînes, ce qui est **invalide en TypeScript** :

```ts
// extrait réel — INVALIDE
@Input() placeholder = ‘’;                       // ‘ ’ = U+2018/U+2019
@ViewChild(‘textarea’) private textareaRef?: …;
protected readonly mode = signal<EditorMode>(‘write’);
body: ‘## Contexte\n\n## Ce que j’ai essayé\n\n## Résultat attendu\n’,  // + apostrophe dans la chaîne
```

Un `grep` des caractères `‘`/`’` sur `src/**/*.ts` remonte **3 fichiers source** concernés :

- `src/app/components/shared/markdown-editor/markdown-editor.ts` → casse le Markdown (forum **et** mini-cours, qui réutilisent ce composant).
- `src/app/components/forum/topic-detail/reaction-bar/reaction-bar.ts` → casse les réactions.
- `src/app/components/user/friend-list/friend-list.ts` → dégât collatéral (liste d'amis).

> N'importe lequel de ces fichiers suffit à faire échouer la compilation : c'est pour ça que **plusieurs systèmes tombent en même temps**. (Les `*.spec.ts` peuvent aussi en contenir — à nettoyer pour `ng test`.)

### 1.2 Correctif

Remplacer **tous** les `‘` et `’` par `'` dans ces fichiers. **Piège** : une apostrophe à l'intérieur d'une chaîne désormais délimitée par `'` doit être échappée ou la chaîne basculée en backticks :

```ts
// AVANT (cassé)
body: ‘## Contexte\n\n## Ce que j’ai essayé\n\n## Résultat attendu\n’,
// APRÈS (backticks pour éviter le conflit d'apostrophe)
body: `## Contexte\n\n## Ce que j'ai essayé\n\n## Résultat attendu\n`,
```

Reste du fichier : `‘write’` → `'write'`, `@ViewChild(‘textarea’)` → `@ViewChild('textarea')`, etc.

### 1.3 Prévention (pour que ça ne revienne pas)

La corruption vient quasi certainement d'un éditeur/outil qui « corrige » automatiquement les apostrophes (copier-coller depuis un traitement de texte, correction typographique de l'OS/IDE). Garde-fous :

- **`.editorconfig`** à la racine + désactiver la *smart quotes / substitution typographique* de l'éditeur.
- **Règle ESLint** `no-irregular-whitespace` et un check dédié interdisant `[‘’“”]` dans les `.ts` (script `grep` en pre-commit).
- **Gate CI** : le workflow existant (`.github/workflows/ci-cd-pvzf-modding-*.yml`) doit lancer `npm run build` (ou `ng build`) et **bloquer la PR** si la compilation échoue — c'est ce qui aurait attrapé ce bug avant la mise en ligne.

### 1.4 Vérification

- `npm run build` passe (0 erreur TS).
- Ouvrir un topic : le Markdown s'affiche **stylé** (titres, listes, liens) et les blocs ``` sont **colorés**. Le câblage CSS est déjà bon : `src/styles.css` importe `./styles/code.css` (l.28) et `angular.json` charge `node_modules/prismjs/themes/prism-tomorrow.css` puis `code.css` les surcharge aux tokens de la charte (§9.6).
- La barre de réactions s'affiche et le toggle fonctionne.

---

## 2. Rendu Markdown — vérifications une fois le build réparé

Le pipeline est correct et n'a **pas** besoin d'être réécrit :

- `MarkdownService` : `markdown-it` (`html:false`) + `DOMPurify` (navigateur) + `Prism` pour la coloration. Contrat « Markdown in / HTML sûr out ».
- `topic-detail.ts` et `lesson-detail.ts` rendent via `bodyHtml()` → `[innerHTML]` sur `.markdown-body`. Identique des deux côtés.

Points à valider visuellement après réparation du build :

- Typographie `.markdown-body` (titres, listes, citations, tableaux, liens) — s'assurer que la feuille `.markdown-body` couvre ces éléments (sinon le HTML est correct mais « plat »).
- Pas de double `<pre>` : la callback `highlight` de markdown-it renvoie déjà `<pre><code>` complet — vérifier qu'aucun wrapper supplémentaire n'est ajouté.
- Liens externes : `target="_blank"` + `rel="nofollow noopener noreferrer"` (hook DOMPurify) — OK.

---

## 3. Réactions emoji + « faire remonter les topics »

### 3.1 Réactions

Une fois `reaction-bar.ts` réparé (§1), les réactions refonctionnent. Deux axes :

- **Affichage** : emojis (état actuel) ou icônes custom PvZ (cf. `forum-ux-fixes.md §2`). Tu peux **élargir le jeu d'emojis**. (!) Ajouter un *type* de réaction n'est pas qu'un changement d'affichage : `ReactionType` est un enum backend → ajouter `laugh`, `confused`, etc. nécessite **migration** (nouvelles valeurs snake_case) + mise à jour de `REACTION_DEFS` côté front. Garder l'enum si on se contente de re-mapper les 6 existants.
- **Accessibilité** (rappel `forum-ux-fixes.md §2.4`) : `aria-pressed`, cible ≥ 44px, état actif non porté par la seule couleur, focus visible.

### 3.2 « Remonter les topics » (ranking / bump)

Objectif : les sujets qui reçoivent des réactions/commentaires **remontent**. Deux mécanismes complémentaires :

**a) Bump par activité (le plus parlant)** — ajouter `LastActivityAt` à `Topic`, mis à jour à chaque **nouveau commentaire** et **nouvelle réaction** ; le tri par défaut « Récent » s'appuie dessus → toute interaction fait remonter le sujet.

```csharp
// Domain/Entities/Forum/Topic.cs (ajout)
[Required] public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
```
```csharp
// CommentService.Create / ReactionService.Toggle (après ajout) :
topic.LastActivityAt = DateTime.UtcNow;   // bump
```
```csharp
// AppDbContext : index de tri
modelBuilder.Entity<Topic>().HasIndex(t => new { t.Status, t.LastActivityAt });
```
Migration `AddTopicLastActivity` (backfill : `LastActivityAt = COALESCE(UpdatedAt, CreatedAt)`).

**b) Tri « Populaire / Hot »** — `TopicSort.Popular` existe déjà (par `Reactions.Count`). Ajouter un tri **Hot** pondéré et amorti dans le temps, pour ne pas figer les vieux sujets très réagis :

```
score = (reactions * 2 + comments * 3) / (heures_depuis_creation + 2)^1.5
```

Pinned toujours en tête (déjà le cas). Calcul possible côté requête (EF) ou en mémoire sur la page.

**Anti-abus** : l'unicité « 1 réaction par user / cible / type » est déjà garantie par index filtré → pas d'inflation triviale du score.

> Interprétation : je lis « le système qui permet de faire remonter les topics » comme **les réactions/commentaires qui boostent le classement**. Si tu visais autre chose (vote ↑/↓ façon Reddit, ou « bump » manuel par l'auteur), dis-le et j'ajuste — le modèle `LastActivityAt` + score couvre la lecture la plus courante.

---

## 4. Mini-cours en blocs (Markdown / Code / Vidéo) réordonnables (drag-and-drop)

### 4.1 De « un seul Markdown » à « une suite de blocs »

Aujourd'hui une `Lesson` a un seul champ `BodyMarkdown`. On passe à un **contenu composé de blocs ordonnés**, chacun d'un type, réorganisables par glisser-déposer.

```
Lesson
└── ContentBlock[] (ordonnés)
     ├── type = markdown  → texte Markdown (éditeur guidé partagé)
     ├── type = code      → extrait structuré (langage, fichier, code)
     └── type = video     → lien vidéo (provider sûr → embed)
```

### 4.2 Modèle de données

Table unique avec discriminateur + colonnes nullables par type (cohérent avec l'approche polymorphe de `Reaction`).

```csharp
// Domain/Entities/Tutorial/ContentBlock.cs
public enum BlockType { Markdown, Code, Video }

public class ContentBlock
{
    [Key] public int Id { get; set; }
    public int    LessonId { get; set; }
    public Lesson Lesson   { get; set; } = null!;

    [Required] public int Order { get; set; }
    [Required] public BlockType Type { get; set; }

    // markdown
    public string? Markdown { get; set; }

    // code
    [MaxLength(30)]  public string? Language { get; set; }
    [MaxLength(120)] public string? FileName { get; set; }
    public string? Code { get; set; }

    // video
    [MaxLength(500)] public string? VideoUrl { get; set; }
    [MaxLength(20)]  public string? VideoProvider { get; set; }   // "youtube" | "vimeo"
    [MaxLength(160)] public string? VideoTitle { get; set; }
}
```

Config EF : FK `LessonId` **cascade**, enum `Type` en `snake_case` (`SnakeCaseLowerEnumConverter<BlockType>`), index `(LessonId, Order)`.

**Migration `AddLessonContentBlocks`** : créer la table, **migrer l'existant** (`Lesson.BodyMarkdown` non vide → un `ContentBlock` `markdown` à `Order=0`), puis **déprécier** `BodyMarkdown` (le garder en lecture seule un temps, ou le retirer dans une 2ᵉ migration une fois la donnée transférée).

### 4.3 API & service

- **DTOs** : `ContentBlockDto` (sortie) / `ContentBlockInput` (entrée, avec `order`).
- **Sauvegarde atomique** (recommandé, calque le pattern des snippets de `TopicService`) : `UpdateLessonRequest` porte la **liste ordonnée complète** des blocs ; le service `RemoveRange` les anciens et reconstruit → simple et transactionnel, et le drag-and-drop n'a qu'à envoyer le nouvel ordre au save.
- **Validation** : par type (markdown non vide, code+langage dans la whitelist alignée sur `AllowedLanguages`/Prism, vidéo = provider autorisé), nb de blocs raisonnable (ex. ≤ 100), tailles cohérentes avec le forum.
- Option : endpoint granulaire `POST /api/tutorial/lessons/{id}/blocks/reorder` (liste d'ids) si on veut réordonner sans tout renvoyer.

### 4.4 Vidéo — sécurité (important)

Ne **jamais** injecter d'iframe arbitraire. Stocker l'URL, **valider le provider** (allowlist YouTube/Vimeo), extraire l'ID et **construire** une URL d'embed canonique côté rendu :

```
youtube → https://www.youtube-nocookie.com/embed/{id}
vimeo   → https://player.vimeo.com/video/{id}
```

`<iframe>` avec `loading="lazy"`, `title` obligatoire (a11y), `allowfullscreen`, sandbox raisonnable. Tout provider hors liste → refus (ou simple lien). (Alternative minimale demandée : autoriser juste des **liens** vidéo dans un bloc Markdown — mais le bloc `video` dédié donne un rendu propre.)

### 4.5 Front — éditeur de blocs en drag-and-drop

`@angular/cdk` (^20.2.14) est **déjà installé** → utiliser `@angular/cdk/drag-drop` :

- `cdkDropList` sur la liste de blocs, `cdkDrag` sur chaque bloc, `(cdkDropListDropped)` → `moveItemInArray` puis recalcul des `order`.
- **Poignée de glisse** `cdkDragHandle` (icône `cursor`/`arrow` du pack PvZ).
- Chaque bloc édite selon son type :
  - `markdown` → réutiliser le composant partagé **`markdown-editor`** (une fois réparé) ;
  - `code` → mêmes champs que les snippets du forum (langage/fichier/code) ;
  - `video` → champ URL + aperçu.
- **Accessibilité du DnD** (cdkDrag au clavier est limité) : fournir en plus des **boutons « Monter / Descendre »** par bloc (`aria-label`), et une région `aria-live` annonçant « Bloc déplacé en position N ». Ne pas piéger le focus.
- Bouton « + Ajouter un bloc » → menu : Markdown / Code / Vidéo.

> Le **même DnD** peut s'appliquer aux **extraits de code du forum** (le champ `Order` existe déjà sur `CodeSnippet`) — amélioration front uniquement, optionnelle.

---

## 5. Récapitulatif des fichiers à toucher

**Correctif build (P0)**
- `shared/markdown-editor/markdown-editor.ts`, `forum/topic-detail/reaction-bar/reaction-bar.ts`, `user/friend-list/friend-list.ts` : `‘ ’` → `'` (backticks si apostrophe interne).
- `.editorconfig` (nouveau), config ESLint, étape build dans les workflows CI.

**Réactions / remontée**
- `Domain/Entities/Forum/Topic.cs` (+`LastActivityAt`), `AppDbContext.cs` (index), migration.
- `CommentService.cs`, `ReactionService.cs` (bump `LastActivityAt`).
- `TopicService.cs` (tri `Hot`), `ForumRecords.cs` + `forum.model.ts` (`TopicSort`).

**Mini-cours en blocs**
- `Domain/Entities/Tutorial/ContentBlock.cs` (nouveau) + `Lesson.cs`/`AppDbContext.cs` + migration.
- `Dtos/Tutorial/TutorialRecords.cs`, `LessonService.cs`, `LessonController.cs`.
- `models/tutorial/tutorial.model.ts`, `tutorial/lesson-editor/*`, `tutorial/lesson-detail/*` (rendu des blocs).

---

## 6. Plan d'exécution

1. **P0** — réparer les guillemets typographiques + gate CI (build). *(rapide, débloque tout)*
2. **P1** — valider rendu Markdown forum + leçons.
3. **P2** — `LastActivityAt` + bump + tri Hot ; (option) élargir/relooker les réactions.
4. **P3** — `ContentBlock` (modèle + migration + API) puis éditeur de blocs DnD + rendu (markdown/code/vidéo).

**Checklist sortie**
- [ ] `ng build` vert ; aucun `‘`/`’`/`“`/`”` dans `src/**/*.ts`.
- [ ] Markdown rendu + coloré (forum & leçons) ; réactions OK.
- [ ] Réagir/commenter fait remonter le topic (tri Récent/Hot).
- [ ] Leçon : blocs réordonnables souris **et** clavier, vidéo en embed sûr (allowlist), a11y annoncée.
