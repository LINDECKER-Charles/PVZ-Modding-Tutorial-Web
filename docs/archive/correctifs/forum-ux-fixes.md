# Forum — Réactions custom, éditeur Markdown guidé, accessibilité & correctif brouillon

> Cible : `back-pvzf-modding` (ASP.NET Core) + `front-pvzf-modding` (Angular standalone, signals).
> Complète : [`forum-system.md`](../specs/forum-system.md), [`charte-graphique.md`](../design/charte-graphique.md), [`assets-a-generer.md`](../design/assets-a-generer.md).
> Statut : correction + amélioration. Dernière feature du lot forum. Dernière maj : 2026-06-08.

---

## 0. Résumé des 4 chantiers

| # | Chantier | Type | Priorité |
|---|---|---|---|
| 1 | **Bug brouillon** : « Sujet introuvable » à la création d'un brouillon | Bug Correctif | P1 |
| 2 | **Réactions = icônes custom PvZ** (au lieu des emojis Unicode) | Feature Évolution | P2 |
| 3 | **Éditeur Markdown guidé & accessible** (barre d'outils, ARIA, onglets) | Feature Évolution | P2 |
| 4 | **Accessibilité des extraits de code** (copier, focus clavier, contraste) | U+267F Évolution | P2 |

---

## 1. Correctif — le brouillon renvoie « Sujet introuvable »

### 1.1 Diagnostic (cause racine confirmée)

Le flux de création (`topic-editor.ts › submitCreate`) crée le topic puis **redirige vers la page de détail** :

```ts
const slug = result?.data;
if (slug) await this.router.navigate(['/forum', slug]);   // -> topic-detail
```

La page de détail charge le sujet via `TopicService.GetBySlug`. Or, côté backend (`TopicService.cs`) :

```csharp
// GetBySlug
if (topic == null || topic.Status != TopicStatus.Published)
    return null;     // <-- un brouillon (Draft) renvoie null
```

→ le contrôleur répond **404 « Topic introuvable. »**. Comme un brouillon n'est jamais `Published`, la redirection tombe systématiquement sur l'erreur. **Même symptôme à l'édition** : `loadForEdit` utilise aussi `getBySlug`, donc **un brouillon est impossible à rouvrir/éditer**.

Aggravant : `TopicService.List` ne renvoie que les `Published`, donc **les brouillons n'apparaissent nulle part** — l'auteur n'a aucun moyen de les retrouver.

> La page de détail (`topic-detail.html`) sait pourtant déjà afficher un brouillon (badge « Brouillon » + bouton « Publier »). Le seul verrou est côté service.

### 1.2 Correctif backend (le cœur du fix)

Autoriser **l'auteur** (et MODDER+/ADMIN) à consulter un topic non publié. On transmet le rôle à `GetBySlug` et on filtre en conséquence.

**`ITopicService` / `TopicService.GetBySlug`** — nouvelle signature avec le rôle :

```csharp
public async Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole)
{
    if (string.IsNullOrWhiteSpace(slug)) return null;

    Topic? topic = await _context.Topics
        .AsNoTracking()
        .Include(t => t.Author)
        .Include(t => t.Category)
        .Include(t => t.CodeSnippets)
        .Include(t => t.TopicTags).ThenInclude(tt => tt.Tag)
        .Include(t => t.Reactions)
        .FirstOrDefaultAsync(t => t.Slug == slug);

    if (topic == null) return null;

    // Brouillon / archivé : visible uniquement par l'auteur ou un modérateur+.
    bool canSeeUnpublished =
        currentUserId.HasValue &&
        (topic.AuthorId == currentUserId.Value ||
         Roles.Rank(currentRole) >= Roles.Rank(Roles.Admin));

    if (topic.Status != TopicStatus.Published && !canSeeUnpublished)
        return null;

    return /* … mapping TopicDetail inchangé … */;
}
```

**`TopicController.GetBySlug`** — passer le rôle et ne compter la vue que pour les topics publiés :

```csharp
[HttpGet("{slug}")]
[AllowAnonymous]
[RateLimit(120, 1)]
public async Task<IActionResult> GetBySlug(string slug)
{
    int? currentUserId = TryGetUserId();
    string? role = Roles.RoleOf(User);

    TopicDetail? topic = await _topicService.GetBySlug(slug, currentUserId, role);
    if (topic == null)
        return NotFound(new { message = "Topic introuvable." });

    if (topic.Status == TopicStatus.Published)   // ne pas gonfler les vues d'un brouillon
        await _topicService.IncrementView(slug);

    return Ok(topic);
}
```

> Modder peut-il voir le brouillon **d'un autre** ? Le code ci-dessus l'autorise à partir d'ADMIN (`Rank >= Admin`). Si tu veux que les MODDER voient aussi tous les brouillons, remplacer par `Rank(currentRole) >= Rank(Roles.Modder)`. Par défaut : **auteur seul + ADMIN+** (plus prudent).

### 1.3 Retrouver ses brouillons (sinon ils restent invisibles)

`List` ne renvoie que `Published`. Ajouter un accès « mes sujets / brouillons » :

- **DTO** : étendre `TopicQuery` avec `bool Mine = false` et `TopicStatus? Status = null`.
- **Service** : si `Mine`, restreindre à `t.AuthorId == currentUserId` et autoriser le filtre `Status` (Draft inclus) ; **interdire** `Mine`/`Status=Draft` pour un appelant anonyme.

```csharp
IQueryable<Topic> q = _context.Topics.AsNoTracking();
if (query.Mine && currentUserId.HasValue)
{
    q = q.Where(t => t.AuthorId == currentUserId.Value);
    if (query.Status.HasValue) q = q.Where(t => t.Status == query.Status.Value);
}
else
{
    q = q.Where(t => t.Status == TopicStatus.Published);   // comportement public inchangé
}
```

Front : un onglet « Mes brouillons » (appelle `?mine=true&status=draft`) dans le forum ou le profil.

### 1.4 Amélioration UX (optionnelle mais recommandée)

Après création **d'un brouillon**, rediriger vers l'**éditeur** (mode édition) plutôt que la page publique — plus logique pour continuer à travailler :

```ts
// submitCreate(), après récupération du slug
const publishing = this.form.value.publish === true;
if (slug) {
  await this.router.navigate(
    publishing ? ['/forum', slug] : ['/forum', slug, 'edit']);
}
```

### 1.5 Tests de non-régression

1. Créer un sujet **sans cocher « Publier »** → redirection sans erreur, badge « Brouillon » visible par l'auteur, bouton « Publier » présent.
2. Se déconnecter / autre compte non-admin → `GET /api/topics/{slug}` du brouillon = **404**.
3. Rouvrir le brouillon via « Éditer » → formulaire pré-rempli (plus de « Sujet introuvable »).
4. Publier → le sujet apparaît dans la liste publique, les vues s'incrémentent.
5. ADMIN → peut ouvrir le brouillon d'un autre ; MODDER simple → 404 (comportement par défaut).

---

## 2. Réactions en icônes custom PvZ

### 2.1 État actuel

`reaction-bar.ts` définit des **emojis Unicode** et les rend en `<span>` :

```ts
const REACTION_DEFS = [
  { type: 'thumbs_up', emoji: 'U+1F44D', label: 'Pouce levé' }, …
];
```
```html
<span class="reaction-emoji" aria-hidden="true">{{ reaction.emoji }}</span>
```

On remplace l'emoji par une **icône custom** du pack `public/assets/pvzf/`, sans toucher au backend (l'enum `ReactionType` reste la **clé interne** ; seul l'affichage change → **aucune migration**).

### 2.2 Mapping proposé (réutilise les assets existants)

| `ReactionType` (clé back) | Libellé UI | Icône (`/assets/pvzf/…`) | Statut asset |
|---|---|---|---|
| `thumbs_up` | « Soleil » (j'aime) | `sun.png` | OK existe |
| `heart` | « Coup de cœur » | `fusion-logo.png` (yin-yang) | OK existe |
| `tada` | « Bravo » | `golden-bean.png` | OK existe |
| `rocket` | « Au top » | `arrow.png` | OK existe |
| `eyes` | « Intéressé » | `book.png` | OK existe |
| `bug` | « Bug » | `warning.png` | OK existe (cf. note) |

> Le mapping est **purement front** : libre à toi de réassigner. Les clés `thumbs_up`…`bug` restent celles stockées en base.

**Option « pack de réactions dédié »** (plus cohérent visuellement) : générer **en une seule passe** (règle de la charte §13) 6 icônes 64×64 contour épais — soleil, yin-yang fusion, golden bean, pousse, cervelle, bug — et les poser dans `public/assets/pvzf/reactions/`. Prompt type (style commun de `assets-a-generer.md`) :

> `Set of 6 cartoon reaction icons in one consistent style (thick dark outline, flat saturated fill, soft shadow), 64x64 each on transparent background: a smiling sun, a green-leaf/golden-sun yin-yang, a golden bean coin, a green sprout, a pink brain, a green bug. [STYLE COMMUN]`

Si on veut que les **clés** reflètent ces thèmes (`sun`, `fusion`, `bean`…), il faut migrer l'enum `ReactionType` + convertir les données → **post-MVP** ; pour l'instant on garde les clés et on change l'image.

### 2.3 Implémentation front

`reaction-bar.ts` — remplacer `emoji` par `icon` (chemin) :

```ts
interface ReactionView { type: ReactionType; icon: string; label: string; count: number; reactedByMe: boolean; }

const REACTION_DEFS = [
  { type: 'thumbs_up', icon: 'assets/pvzf/sun.png',          label: 'Soleil' },
  { type: 'heart',     icon: 'assets/pvzf/fusion-logo.png',  label: 'Coup de cœur' },
  { type: 'tada',      icon: 'assets/pvzf/golden-bean.png',  label: 'Bravo' },
  { type: 'rocket',    icon: 'assets/pvzf/arrow.png',        label: 'Au top' },
  { type: 'eyes',      icon: 'assets/pvzf/book.png',         label: 'Intéressé' },
  { type: 'bug',       icon: 'assets/pvzf/warning.png',      label: 'Bug' },
] as const;
```

`reaction-bar.html` — `<img>` décoratif (le `<button>` porte déjà `aria-label`/`aria-pressed`) :

```html
<img class="reaction-icon" [src]="reaction.icon" alt="" aria-hidden="true"
     width="24" height="24" loading="lazy" decoding="async" />
@if (reaction.count > 0) { <span class="reaction-count">{{ reaction.count }}</span> }
```

### 2.4 Accessibilité & charte (à conserver/renforcer)

- `aria-label` déjà présent (`label + ' (' + count + ')'`), `aria-pressed` reflète `reactedByMe` → **garder**.
- **Cible tactile ≥ 44×44px** sur `.reaction-chip` (charte §12). Icône à 24px dans un bouton à 44px mini.
- État **actif** : ne pas reposer sur la couleur seule → ajouter un **contour `--sun-deep`** + fond `--sun-glow` (charte) en plus du `aria-pressed`.
- **Focus visible** : `outline 3px var(--sun-deep)` (jamais supprimé).
- `loading="lazy"` + dimensions fixes pour éviter le layout shift.
- Optionnel : `<img>` → masque CSS (`mask-image`) si on veut teinter l'icône selon l'état (actif = doré), mais les PNG peints rendent mieux en image directe.

---

## 3. Éditeur Markdown guidé & accessible

### 3.1 État actuel & manques

`topic-editor.html` propose un **`<textarea>` brut + une preview** (`MarkdownService.render`, déjà fonctionnel : markdown-it `html:false` + DOMPurify + Prism). Le rendu marche, mais :

- **aucun guidage** : pas de barre d'outils, l'utilisateur doit connaître la syntaxe Markdown ;
- **mobile** : la grille « textarea | preview » côte à côte est inutilisable sur petit écran ;
- **a11y** : pas de raccourcis, pas d'aide reliée au champ, preview non annoncée.

### 3.2 Cible : composant `markdown-editor` réutilisable

Extraire un composant autonome `components/shared/markdown-editor/` (réutilisable forum **et** futurs mini-cours du tutoriel), piloté par un `FormControl` :

```
[ Écrire | Aperçu ]            ← onglets (tablist ARIA) sur mobile, côte-à-côte ≥ md
┌─────────────────────────────┐
│ B  I  H  “”  </> ⌗ • 1. U+1F517 U+1F5BC │ ← barre d'outils (role="toolbar")
├─────────────────────────────┤
│ textarea (aria-describedby) │
└─────────────────────────────┘
aide repliable : « Aide Markdown » (cheatsheet)
```

**API** : `@Input() control: FormControl<string>`, `@Input() maxLength`, `@Input() placeholder`. La preview réutilise `MarkdownService`.

### 3.3 Barre d'outils (insertion de syntaxe)

Chaque bouton enveloppe/insère la syntaxe autour de la sélection du `<textarea>` (via `selectionStart`/`selectionEnd`), puis restaure le focus et la sélection :

| Bouton | Action | Raccourci |
|---|---|---|
| **B** Gras | `**…**` | Ctrl/Cmd+B |
| *I* Italique | `*…*` | Ctrl/Cmd+I |
| H Titre | `## …` en début de ligne | Ctrl/Cmd+H |
| “” Citation | `> …` | — |
| `</>` Code inline | `` `…` `` | Ctrl/Cmd+E |
| ⌗ Bloc de code | ` ```lang \n … \n ``` ` | — |
| • Liste | `- …` | — |
| 1. Liste num. | `1. …` | — |
| U+1F517 Lien | `[texte](url)` | Ctrl/Cmd+K |
| U+1F5BC Image | `![alt](url)` | — |

Helper d'insertion (principe) :

```ts
private wrap(before: string, after = before): void {
  const ta = this.textarea.nativeElement;
  const { selectionStart: s, selectionEnd: e, value } = ta;
  const sel = value.slice(s, e);
  const next = value.slice(0, s) + before + sel + after + value.slice(e);
  this.control.setValue(next);
  queueMicrotask(() => { ta.focus(); ta.setSelectionRange(s + before.length, e + before.length); });
}
```

Utiliser les **icônes custom** (`book`, `paper`, etc.) ou un set d'icônes 64×64 du pack #31 (charte) plutôt que des glyphes texte, pour rester dans la DA.

### 3.4 Accessibilité (exigence forte)

- Conteneur barre d'outils : `role="toolbar"` + `aria-label="Mise en forme"` ; **navigation flèches** entre boutons (roving tabindex) ; chaque bouton `type="button"` + `aria-label` explicite + `title`.
- `<textarea>` : `<label>` lié, `aria-describedby` pointant vers l'aide Markdown + le compteur de caractères.
- **Onglets Écrire/Aperçu** : `role="tablist"` / `role="tab"` (`aria-selected`) / `role="tabpanel"`. La preview reçoit `aria-live="polite"` discret (ou est annoncée à l'activation de l'onglet).
- Raccourcis clavier sans casser ceux du navigateur ; ne jamais piéger le focus (Échap sort des menus éventuels).
- Cibles ≥ 44px, focus visible (charte §12), `prefers-reduced-motion` respecté.
- **Guidage** : placeholder utile, lien « Aide Markdown » repliable (`<details>`), et **modèles** pré-remplis (squelette « Question » : Contexte / Ce que j'ai essayé / Résultat attendu ; squelette « Tutoriel » : Prérequis / Étapes / Résultat).

### 3.5 « Est-ce que ça marche ? » — points à vérifier

- La preview se met à jour : `bodyCtrl.valueChanges` → `markdown.render` (OK dans le code actuel). Vérifier que les CSS `.markdown-body` et les thèmes Prism sont **bien importés** (sinon la coloration ne s'affiche pas → impression que « ça ne marche pas »).
- SSR : `MarkdownService` rend le HTML sans DOMPurify côté serveur (gate `isPlatformBrowser`) — la sanitization a lieu au (re)render navigateur. OK.
- Le `[innerHTML]` de la preview doit être alimenté par la **sortie sanitizée** (cas actuel) — ne jamais injecter le Markdown brut.

### 3.6 Lib vs maison

Recommandé : **composant maison** (léger, contrôle total de l'a11y et de la DA, pas de dépendance lourde). On garde `markdown-it`/`DOMPurify`/`Prism` déjà en place. Une lib clé-en-main (ex. ngx-markdown-editor) imposerait son propre style et son a11y, à rebours de la charte.

---

## 4. Extraits de code accessibles

### 4.1 État actuel

`topic-detail.html` rend chaque snippet en `figure/figcaption` + `<pre><code [innerHTML]=highlightCode(...)>`. Corrects sémantiquement, mais manquent : **bouton copier**, **focus clavier** sur la zone scrollable, indication de langue accessible, conformité contraste de la charte (§9.6).

### 4.2 Améliorations

1. **Bouton « Copier »** dans la barre de titre (charte §9.6 : barre bois + nom de fichier + copier en `--sun`) :

```html
<figcaption class="snippet-head">
  <div class="snippet-titles">
    @if (snippet.title) { <span class="snippet-title">{{ snippet.title }}</span> }
    @if (snippet.fileName) { <code class="snippet-file">{{ snippet.fileName }}</code> }
  </div>
  <span class="snippet-lang">{{ snippet.language }}</span>
  <button type="button" class="copy-btn" (click)="copy(snippet.code, snippet.id)"
          [attr.aria-label]="'Copier l’extrait ' + (snippet.fileName || snippet.language)">
    <img src="assets/pvzf/check.png" alt="" aria-hidden="true" width="18" height="18" />
    <span>{{ copiedId() === snippet.id ? 'Copié' : 'Copier' }}</span>
  </button>
</figcaption>
<pre class="snippet-pre language-{{ snippet.language }}" tabindex="0"
     [attr.aria-label]="'Extrait de code ' + snippet.language"><code
     [innerHTML]="md.highlightCode(snippet.code, snippet.language)"></code></pre>
```

```ts
protected readonly copiedId = signal<number | null>(null);
async copy(code: string, id: number) {
  try { await navigator.clipboard.writeText(code); this.copiedId.set(id);
        setTimeout(() => this.copiedId.set(null), 2000); }
  catch { this.toaster.error('Copie impossible.'); }
}
```

Feedback « Copié » annoncé via une **région `aria-live="polite"`** (ou `role="status"`).

2. **Focus clavier** : `tabindex="0"` + `aria-label` sur le `<pre>` pour que les utilisateurs clavier puissent faire défiler un bloc large ; overflow horizontal stylé avec indicateur visuel.

3. **Contraste** (charte §9.6) : fond `#241B12`, mots-clés `--sun`, chaînes `--leaf-bright`, commentaires `--ink-soft` éclairci, types `--brain` clair → **viser AA (≥ 4.5:1)** sur le fond sombre. Adapter/écraser le thème Prism par défaut avec ces tokens (ne pas laisser le thème par défaut peu contrasté).

4. **Côté éditeur** (champ code des snippets) : `<label>` déjà présent ; conserver `spellcheck="false"`, police mono (`--font-mono`), et envisager l'insertion de tabulation (option) sans piéger le focus (laisser Échap/Tab sortir pour l'a11y — préférer un bouton « indenter » plutôt que capturer Tab).

5. **Sélecteur de langue** : la liste de l'éditeur (`languages`) doit rester **alignée** sur la whitelist backend (`AllowedLanguages` de `TopicService`) — déjà le cas ; tout ajout doit se faire des deux côtés **et** dans les grammaires Prism importées par `MarkdownService`.

---

## 5. Récapitulatif des fichiers à toucher

**Backend**
- `Infrastructure/Services/Application/Forum/ITopicService.cs` + `TopicService.cs` : signature `GetBySlug(..., currentRole)` ; logique brouillon ; `List` avec `Mine`/`Status`.
- `API Layer/Controllers/Forum/TopicController.cs` : passer le rôle, `IncrementView` conditionnel.
- `API Layer/Dtos/Forum/ForumRecords.cs` : `TopicQuery` (+ `Mine`, `Status`).

**Frontend**
- `models/forum/forum.model.ts` : `TopicQuery` (+ `mine`, `status`).
- `components/forum/topic-detail/reaction-bar/` (`.ts` `.html` `.css`) : icônes custom + a11y.
- `components/shared/markdown-editor/` (nouveau) : éditeur guidé ; intégré dans `topic-editor.html` (et réutilisable pour les mini-cours tutoriel).
- `components/forum/topic-detail/topic-detail.(html|ts|css)` : bouton copier + `tabindex` + contraste snippets.
- `services/forum/markdown.service.ts` : (au besoin) thème Prism aux tokens de la charte.
- `services/request/forum/topic.service.ts` : méthode « mes brouillons ».

---

## 6. Plan d'exécution & checklist

**Étape 1 ([rouge]) — Brouillon** : correctif backend `GetBySlug` + `IncrementView` conditionnel → tests §1.5. Puis `Mine`/`status` + onglet « Mes brouillons ». *(petit, à livrer en premier)*

**Étape 2 — Réactions** : remap icônes custom + a11y (cible 44px, focus, état non-couleur). *(front only)*

**Étape 3 — Éditeur** : composant `markdown-editor` (toolbar + onglets + aide + modèles), intégration `topic-editor`. Vérifier import des CSS markdown/Prism.

**Étape 4 — Snippets** : bouton copier (+ `aria-live`), focus clavier, contraste thème Prism.

**Checklist accessibilité (avant livraison)**
- [ ] Tout bouton a un `aria-label` ou un texte ; états non portés par la seule couleur.
- [ ] Cibles ≥ 44×44px ; focus visible partout (jamais `outline:none` nu).
- [ ] Toolbar : `role="toolbar"`, navigation flèches, raccourcis sans conflit.
- [ ] Onglets Écrire/Aperçu : rôles `tablist/tab/tabpanel`, `aria-selected`.
- [ ] Contraste AA sur la prose, les boutons or, et **chaque couleur de syntaxe** sur `#241B12`.
- [ ] `prefers-reduced-motion` respecté ; images décoratives `alt=""`.
- [ ] Le brouillon est éditable par son auteur et **404** pour les autres.
```
