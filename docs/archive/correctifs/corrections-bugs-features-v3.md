# Corrections v3 — bugs bloquants, nettoyage UI & features (Forum / Tutoriel / Admin / i18n)

> **Cible** : `front-pvzf-modding` (Angular 20, standalone, signals, `@angular/cdk`) + `back-pvzf-modding` (ASP.NET Core).
> **Complète** : [`plan-implementation-forum-tutorial.md`](../plans/plan-implementation-forum-tutorial.md), [`forum-ux-fixes.md`](forum-ux-fixes.md), [`forum-tutorial-fixes-v2.md`](forum-tutorial-fixes-v2.md), [`design-brief-forum-tutorial.md`](../design/design-brief-forum-tutorial.md).
> **Statut** : lot de correctifs + évolutions issues des tests utilisateur. **Dernière maj : 2026-06-08.**
> **Note** : tous les chemins ci-dessous sont **vérifiés dans le code actuel**. Diagnostic + fix + fichiers pour chaque point.

---

## 0. TL;DR — ordre de bataille

| # | Point | Type | Prio |
|---|---|---|---|
| 1 | **400 à la création d'une leçon** (`BodyMarkdown` requis non envoyé) | Bug | P0 |
| 2 | **Preview Markdown du forum** ne s'affiche pas | Bug | P0 |
| 3 | **Détection de langue** → navigateur **uniquement** (corriger les erreurs) | Bug | P1 |
| 4 | **Langue dans l'URL** (`/:lang/...`) pour l'indexation SEO | Feature | P1 |
| 5 | **Toggle de langue non synchronisé** avec la langue active | Bug | P1 |
| 6 | **Flash blanc** au toggle brouillon | Bug | P2 |
| 7 | **« Home » collé à « FusionDocs »** dans la nav | Style | P2 |
| 8 | **Emojis d'interface** (forum + search) → icônes PvZ custom | Style | P2 |
| 9 | **Checkboxes au thème par défaut** → composant stylé PvZ | Style | P2 |
| 10 | **Search** : vraie barre de recherche + Entrée → page de recherche | Feature | P2 |
| 11 | **Up/down vote** pour les questions du forum | Feature | P3 |
| 12 | **Sidebar visuelle** de création de blocs (éditeur de leçon) | Feature | P3 |
| 13 | **Réduction (collapse) des blocs** pour faciliter la réorganisation | Feature | P3 |
| 14 | **Variantes de langue par leçon** (décliner en N langues) | Feature | P3 |
| 15 | **Filtre par langue dans les tutoriels** | Feature | P3 |
| 16 | **Retirer le dashboard de modération** → côté admin | Feature | P3 |
| 17 | **Gestion user** : voir (chronologique) & supprimer ses messages | Feature | P3 |
| 18 | **Bouton « Rejoindre notre Discord »** sur la home | Feature | P3 |

Faire **1 → 2 → 3 → 4/5** d'abord (ils cassent ou dégradent l'usage), puis le nettoyage UI (6–10), puis les features (11–18).

---

## P0 — Bugs bloquants

### 1. 400 Bad Request à la création d'une leçon

**Diagnostic (cause racine).** Le DTO backend exige `BodyMarkdown` (paramètre positionnel **non nullable**) alors que le front n'envoie que `blocks` :

- Back : `API Layer/Dtos/Tutorial/TutorialRecords.cs` → `CreateLessonRequest(string Title, string? Summary, string BodyMarkdown, bool Publish, List<ContentBlockInput>? Blocks = null, int? Difficulty = null)`.
- Front : `components/tutorial/lesson-editor/lesson-editor.ts` (méthode submit) envoie `{ title, summary, blocks, publish, difficulty }` — **`bodyMarkdown` absent** → le model binding échoue → **400**.
- Or `LessonService.Create` **reconstruit déjà** `BodyMarkdown` à partir des blocs en interne.

**Fix (le plus propre).** Rendre `BodyMarkdown` **optionnel** dans le DTO (`string? BodyMarkdown = null`) et laisser le service le synthétiser depuis `Blocks`. Vérifier idem sur `UpdateLessonRequest`.
*Alternative si on veut garder le champ requis* : que le front envoie un `bodyMarkdown` synthétisé (concat des blocs markdown).

**Fichiers** : `Dtos/Tutorial/TutorialRecords.cs` (DTO), `Infrastructure/Services/.../Tutorial/LessonService.cs` (confirmer la synthèse), `services/request/tutorial/lesson.service.ts` + `lesson-editor.ts` (payload).

**Test** : créer une leçon avec uniquement des blocs → 201, plus de 400 ; édition idem ; brouillon idem.

---

### 2. La preview Markdown du forum ne s'affiche pas

**Diagnostic.** Le pipeline est correct (`markdown-editor` : `valueChanges` → `MarkdownService.render` → `[innerHTML]`, onglets Écrire/Aperçu) et Prism est bien chargé. Le point manquant probable est la **feuille de styles `.markdown-body`** : sans elle, le HTML rendu est **non stylé / paraît brut** (titres, listes, citations « plats »), ce qui donne l'impression que « ça ne marche pas ».

**Fix.**
- Vérifier que `.markdown-body` est bien **défini et importé** (cf. `src/styles.css` qui importe `styles/code.css` pour Prism — s'assurer qu'une feuille couvre aussi `.markdown-body` : titres, listes, blockquotes, tableaux, liens, `code` inline).
- Confirmer que l'onglet **Aperçu** alimente bien le `[innerHTML]` avec la **sortie sanitizée** (pas le markdown brut) et que le `valueChanges` se propage (OnPush → `markForCheck` si besoin).
- SSR : `MarkdownService` saute DOMPurify côté serveur (gate `isPlatformBrowser`) → re-render navigateur OK.

**Fichiers** : `components/shared/markdown-editor/markdown-editor.(ts|html|css)`, `services/forum/markdown.service.ts` (ou équivalent), `src/styles.css` + `styles/*.css`.

**Test** : taper `## Titre`, une liste, un bloc ```` ``` ```` → l'aperçu affiche un rendu **stylé et coloré**.

---

## P1 — Internationalisation (langue)

### 3. Détection de langue : navigateur uniquement

**Diagnostic.** Aujourd'hui `services/core/language.ts › init()` applique une **chaîne de priorité** : choix explicite persistant → **navigateur** → **serveur `/detect`** (claim de compte / `Accept-Language`). L'appel `i18n.detect()` est **asynchrone** et **réécrit la langue après coup** (`this.apply(lang)`), ce qui provoque des **changements de langue intempestifs** (les « erreurs de détection » constatées) et un éventuel flash de re-traduction.

**Fix.** Ne garder que **navigateur** (et le choix explicite persistant prioritaire). Concrètement, dans `init()` :
- conserver la branche `stored && explicit` ;
- sinon `apply(matchNavigatorLanguage(navigator.languages ?? [navigator.language]))` ;
- **supprimer l'appel `this.i18n.detect()`** (et l'override async). On peut conserver `getLanguages()` (liste d'affichage), qui ne change pas la langue.
- SSR : continuer à renvoyer `DEFAULT_LANGUAGE` (pas de `navigator`).

> `matchNavigatorLanguage` / `canonicalLanguage` (`models/i18n/i18n.model.ts`) sont OK. Note : `zh-tw`/`zh-hk` sont mappés sur `zh-Hans` (seule variante chinoise supportée) — pragmatique, à documenter ; ce n'est pas la cause des erreurs.

**Fichiers** : `services/core/language.ts` (init), éventuellement retrait du composant de debug `components/admin/dev-test/lang-detection-test/*` une fois validé.

---

### 4. Langue dans l'URL (`/:lang/...`) pour le SEO

**Diagnostic.** Le routing **n'est pas préfixé par la langue** : la nav pointe vers `/`, `/forum`, `/tutorial`, `/search`… (cf. `nav-bar.component.html`). Impossible d'indexer/servir une URL par langue, ni d'avoir des `hreflang`.

**Fix (structurant — à cadrer).**
- Introduire un segment `/:lang` en tête de routes (`app.routes.ts`) : wrapper les routes existantes sous un parent `:lang` + **redirection** quand la langue est absente (vers la langue détectée, cf. #3) ou invalide (vers `DEFAULT_LANGUAGE`).
- **Guard/resolver de langue** : lit `:lang`, valide via `canonicalLanguage`, appelle `LanguageService` pour aligner la langue active sur l'URL (et inversement au changement de langue → re-naviguer en remplaçant le segment).
- Mettre à jour **tous les `routerLink`** pour inclure la langue courante (helper ou directive), et les **canonicals / `hreflang`** (SSR `server.ts`, balises `<link rel="alternate" hreflang>`).
- Synchroniser avec le switcher (#5) : changer de langue = re-naviguer sur la même page avec le nouveau préfixe.

**Fichiers** : `app/app.routes.ts`, `app/app.config.ts`, `src/server.ts` (SEO/SSR), `nav-bar.component.html` (+ tous les `routerLink`), `services/core/language.ts`.

> Chantier transversal (tous les liens). À faire en une passe dédiée, avec une **décision** : préfixe pour **toutes** les langues (`/en/...`) ou langue par défaut **sans** préfixe (`/forum` = en, `/fr/forum`) ? Recommandé pour le SEO : **toutes préfixées** (`/en/...`).

---

### 5. Toggle de langue non synchronisé

**Diagnostic.** `language-switcher.component.html` lie la valeur via `[value]="current()"` sur le `<select>`. Le binding `[value]` d'un `<select>` ne **resélectionne pas** fiablement l'option quand les `options()` arrivent **après** (liste chargée en async via `i18n.getLanguages()`) ou quand `current()` change après coup (override serveur — réglé par #3). Résultat : le `<select>` affiche une valeur **désynchronisée** de la langue active.

**Fix.** Piloter la sélection sur l'**option** plutôt que sur le select :

```html
<option [value]="lang.code" [selected]="lang.code === current()">{{ lang.nativeName }}</option>
```

(ou passer le `<select>` en `[ngModel]`/`FormControl` lié à un signal `current`). Combiné au fix #3 (plus d'override async), la sélection reste alignée.

**Fichiers** : `components/misc/language-switcher/language-switcher.component.html` (+ `.ts` si bascule ngModel).

---

## P2 — Nettoyage UI

### 6. Flash blanc au toggle brouillon

**Diagnostic.** Le toggle (onglet « Mes brouillons » / filtre) déclenche un **rechargement complet** qui **vide la liste** pendant le fetch (`reloadFromStart()` côté `topic-list`), d'où l'écran qui « blanchit » le temps de la requête.

**Fix.** Ne pas vider la liste pendant le chargement : conserver les données précédentes et afficher un **état de chargement non destructif** (skeletons par-dessus / overlay), ou ne remplacer la liste qu'à l'arrivée des résultats. Transition douce, `prefers-reduced-motion` respecté.

**Fichiers** : `components/forum/topic-list/topic-list.(ts|html|css)`.

---

### 7. « Home » collé à « FusionDocs » dans la nav

**Diagnostic.** `.nav-container` est `flex items-center justify-between gap-4` avec 3 enfants (brand, `nav-desktop`, controls). Le `gap-4` (1rem) et le rendu de la marque (text-stroke épais) rendent la marque et le **premier lien « Home » trop proches**.

**Fix.** Aérer la séparation marque ↔ menu : par ex. donner au `.nav-desktop` une **marge de début** (`margin-inline-start`) ou augmenter le `gap`, voire centrer le menu (`margin-inline: auto`) pour détacher nettement le brand. Vérifier le rendu aux breakpoints (480/768/1024/1280).

**Fichiers** : `components/misc/nav-bar/nav-bar.component.css` (`.nav-container`, `.nav-desktop`, `.nav-brand`).

---

### 8. Emojis d'interface (forum + search) → icônes PvZ

**Diagnostic.** Les templates forum et search utilisent des **emojis Unicode** dans l'UI (badges/boutons/titres) — repérés notamment : `U+2753 U+1F4D8 U+1F525 U+1F50D/⌕ U+1F4CC U+1F512 ✓ U+1FAA7 U+1F331` (≈ 17 occurrences sur les composants forum + discovery). À distinguer des **emojis de réaction** (qui, eux, utilisent déjà les icônes custom).

**Fix.** Remplacer chaque emoji d'interface par l'asset PvZ correspondant (`assets/pvzf/*.png`), avec `alt=""`/`aria-hidden` (le libellé/`aria-label` portant le sens). Mapping suggéré : Question→`bubble`/`brain`, Tutoriel→`book`/`panneau`, Hot→`sun`/`warning`, Recherche→icône loupe custom (à générer si absente), Épinglé→`ruban`, Verrouillé→`silver-lock`, Résolu→`check`, Catégorie forum→`panneau`, pousse/empty→`plant`.

**Fichiers** : templates de `components/forum/**` et `components/search/discovery/*`. (Faire un grep des caractères emoji pour lister les occurrences exactes avant remplacement.)

> Icône **loupe** : si aucun asset n'existe, la générer dans le pack (cf. `assets-a-generer.md`, style commun) plutôt qu'un glyphe.

---

### 9. Checkboxes au thème par défaut

**Diagnostic.** Au moins une checkbox native non stylée subsiste (`components/user/profil/toggle-visibility/toggle-visibility.component.html` : `<input type="checkbox" …>` brut). D'autres cases/segments peuvent exister dans les filtres.

**Fix.** Créer (ou réutiliser) un **composant toggle/checkbox PvZ** stylé (tokens charte, état actif non porté par la seule couleur, focus visible, cible ≥ 44px) et remplacer les `<input type="checkbox">` natifs. Faire un **audit** : grep `type="checkbox"` sur `src/**` et lister toutes les occurrences à reskin.

**Fichiers** : nouveau `components/shared/checkbox|toggle/*` ; `toggle-visibility.component.*` + autres résultats du grep.

---

### 10. Search : vraie barre de recherche + Entrée → page de recherche

**Diagnostic.** La recherche existe comme **page dédiée** (`components/search/discovery/`) avec saisie inline ; la nav n'a qu'un **lien** `/search` (pas de champ avec navigation au clavier). Charles veut une **barre de recherche** dans la nav où **Entrée** (sans cliquer un résultat) **amène sur la page de recherche** avec la requête.

**Fix.**
- Remplacer le lien `/search` de la nav par un **champ de recherche** ; sur `Enter` → `router.navigate(['/search'], { queryParams: { q } })` (avec préfixe langue, cf. #4).
- La page `discovery` lit `q` depuis les `queryParams` et lance la recherche ; conserver le filtre de scope (Tout / Tutoriel / Forum), le hot strip et le nuage de tags.

**Fichiers** : `components/misc/nav-bar/nav-bar.component.(html|ts)`, `components/search/discovery/discovery.(ts|html)`.

---

## P3 — Features

### 11. Up / down vote pour les questions du forum

**Diagnostic.** Le forum a un système de **réactions** (`ReactionType` enum, `ReactionService`), pas de vote ↑/↓ ni de **score**.

**Fix (recommandé).** Ajouter un **vote dédié** distinct des réactions :
- Back : champ `Score` (ou calcul) sur `Topic` + entité/valeurs de vote `up`/`down` (réutiliser le pattern `Reaction` avec unicité « 1 vote / user / cible » ; un re-vote inverse/annule). Migration. Exposer le score + le vote courant de l'utilisateur dans le `TopicDetail` DTO.
- Réserver le vote aux **questions** (pas aux tutoriels) si souhaité.
- Front : composant **vote ↑/↓** (état actif, a11y `aria-pressed`, cible ≥ 44px) sur `topic-detail` (et éventuellement les commentaires/réponses) ; tri « Hot/Top » peut intégrer le score (cf. plan §A1).

**Fichiers** : `Domain/Entities/Forum/*` (+ migration), `ReactionService`/nouveau `VoteService`, `TopicService` (score + tri), DTOs `ForumRecords.cs`, `models/forum/forum.model.ts`, `components/forum/topic-detail/*`.

> **Décision** : vote séparé (propre) **ou** ajout de valeurs à l'enum de réactions (plus simple mais mélange les sémantiques). Recommandé : **vote séparé**.

---

### 12. Sidebar visuelle de création de blocs (éditeur de leçon)

**Diagnostic.** Aujourd'hui l'ajout de bloc passe par un **menu déroulant** « Add Block » (`lesson-editor.html`) listant types (markdown, code, video, image, gallery, compare) + une palette de callouts (familles repliables). Pas de **sidebar persistante**.

**Fix.** Transformer en **palette latérale persistante** (style maquette `design/app/lesson-editor.jsx`) : panneau accordéon par **famille** (Structure · Pédagogie · Alerte · Média · Lore), items visuels (icône + nom), **insertion en 1 clic** pré-remplie + **drag-vers-canvas** (CDK déjà en place). Aperçu live du bloc inséré.

**Fichiers** : `components/tutorial/lesson-editor/lesson-editor.(ts|html|css)` (+ données catalogue, cf. plan §C).

---

### 13. Réduction (collapse) des blocs

**Diagnostic.** Chaque bloc est draggable (CDK) avec Monter/Descendre/Supprimer, mais reste **déplié** → liste longue, réorganisation pénible.

**Fix.** Ajouter un **toggle de réduction** sur l'en-tête de chaque bloc (`toggleBlockCollapse(uid)` + `Set` des `uid` réduits). À l'état réduit : afficher seulement type + titre/nom (et la poignée), masquer le corps → drag-and-drop et réordonnancement bien plus faciles. A11y : bouton `aria-expanded`, cible ≥ 44px.

**Fichiers** : `components/tutorial/lesson-editor/lesson-editor.(ts|html|css)`.

---

### 14. Variantes de langue par leçon

**Diagnostic.** La base **supporte déjà** les groupes de traduction : `Module.Language` (requis), `Module.TranslationGroupId` / `Lesson.TranslationGroupId` (`Guid?`), et `LessonService.LinkTranslation()` (vérifie des langues différentes, assigne un `TranslationGroupId` partagé) ; une UI de liaison existe dans `lesson-editor`. La feature est donc **largement implémentée** — à **finir/fiabiliser et exposer**.

**Fix.** Vérifier et soigner le parcours « décliner une leçon en N langues » :
- UI de **création de variante** depuis une leçon (« Ajouter une traduction » → nouvelle leçon dans le même `TranslationGroupId`, langue différente).
- **Switcher « ce contenu en FR/EN/… »** côté lecture (`lesson-detail`) listant les variantes du groupe.
- Garde-fous : une seule leçon par langue dans un groupe (déjà validé service-side) ; bandeau « pas encore traduit, voici la version X ».

**Fichiers** : `Infrastructure/Services/.../Tutorial/LessonService.cs` (LinkTranslation — OK), `components/tutorial/lesson-editor/*` (liaison), `components/tutorial/lesson-detail/*` (switcher variantes), DTOs si besoin.

---

### 15. Filtre par langue dans les tutoriels

**Diagnostic.** Le backend **supporte déjà** le filtre : `TutorialQuery(string? Language, bool AllLanguages, bool IncludeDrafts)` ; les modules portent `Language`. Manque le **filtre côté UI** du cursus.

**Fix.** Brancher un **sélecteur de langue** sur la page cursus (préréglé sur la langue courante, option « Toutes ») → passe `language`/`allLanguages` à la requête. Aligner sur le filtre de langue du forum pour la cohérence.

**Fichiers** : `components/tutorial/curriculum/curriculum.(ts|html)`, `services/request/tutorial/*` (param de requête), `models/tutorial/tutorial.model.ts`.

---

### 16. Retirer le dashboard de modération → côté admin

**Diagnostic.** Il existe un dashboard de modération : front `components/moderation/dashboard/*` (sections « Mes brouillons / À relire / Récemment mis à jour »), backend `API Layer/Controllers/Tutorial/ModerationController.cs` (`GET /api/moderation/dashboard`, `Roles.ModderPolicy`), lien nav `/moderation` (gating modder). C'est un tableau de bord **personnel**, pas une vraie modération.

**Fix.**
- **Retirer** : composant `components/moderation/*`, route `/moderation`, liens nav (desktop + drawer dans `nav-bar.component.html`), `ModerationController` + service associé.
- **Réimplanter côté admin** ce qui est utile (file « à relire », brouillons d'équipe) dans l'espace **admin** existant (`components/admin/**`, routes `/admin/*`), réservé ADMIN.

**Fichiers** : suppression `components/moderation/**`, `ModerationController.cs` (+ service) ; ajout dans `components/admin/**` + routes ; nettoyage `nav-bar.component.html` et `app.routes.ts`.

---

### 17. Gestion utilisateur : voir & supprimer ses messages

**Diagnostic.** L'admin gère les **comptes** (`AdminController` : list/get/update/role/delete par e-mail ; front `components/admin/action/admin-users/*` + `admin/user/admin-user-detail/*`). Mais **aucun endpoint** ne liste ni ne supprime **tous les messages** (topics + commentaires) d'un utilisateur.

**Fix.**
- Back : endpoints admin, ex. `GET /api/admin/users/{id}/content` (topics + commentaires **chronologiques**, paginés) et `DELETE` ciblé (réutiliser les suppressions existantes de `TopicService`/`CommentService`), réservés ADMIN, journalisés (audit logs déjà présents).
- Front : dans `admin-user-detail`, un onglet **« Messages »** listant chronologiquement topics & commentaires avec action **Supprimer** (confirmation), états vide/chargement.

**Fichiers** : `API Layer/Controllers/Admin/AdminController.cs` (+ service), `TopicService`/`CommentService` (suppression réutilisée), `components/admin/user/admin-user-detail/*`.

---

### 18. Bouton « Rejoindre notre Discord » sur la home

**Diagnostic.** La home (`components/misc/home/home.component.html`) a une **hero** et un **panneau CTA** final (≈ lignes 140–163). L'asset `assets/pvzf/discord.png` est disponible.

**Fix.** Ajouter un bouton/lien Discord dans le panneau CTA (ou après les CTA de la hero) :

```html
<a href="<URL_DISCORD>" target="_blank" rel="noopener noreferrer" class="btn-ghost">
  <img src="assets/pvzf/discord.png" alt="" aria-hidden="true" width="20" height="20" />
  {{ 'home.cta.joinDiscord' | translate }}
</a>
```

Ajouter la clé i18n `home.cta.joinDiscord` dans les 8 langues. Renseigner l'URL d'invitation réelle.

**Fichiers** : `components/misc/home/home.component.(html|css)`, fichiers de traduction `public/i18n/*` (ou équivalent).

---

## Checklist de sortie

- [ ] Création/édition de leçon : plus de 400 (DTO `BodyMarkdown` optionnel, synthèse service).
- [ ] Preview Markdown forum : rendu **stylé + coloré** (`.markdown-body` + Prism).
- [ ] Langue : détection **navigateur uniquement** (plus d'override `/detect`) ; switcher **synchronisé** ; `/:lang/...` dans l'URL + `hreflang`.
- [ ] Plus de flash blanc au toggle brouillon ; nav « Home » détaché de la marque.
- [ ] Aucun emoji d'interface restant (forum + search) ; checkboxes au thème PvZ.
- [ ] Barre de recherche : Entrée → page de recherche avec `q`.
- [ ] Vote ↑/↓ sur les questions ; sidebar de blocs + collapse dans l'éditeur de leçon.
- [ ] Variantes de langue par leçon (création + switcher lecture) ; filtre langue cursus.
- [ ] Dashboard modération retiré ; fonctions utiles déplacées en admin.
- [ ] Admin : voir (chronologique) & supprimer les messages d'un utilisateur.
- [ ] Bouton Discord sur la home (clé i18n + URL).
- [ ] A11y rappelée partout : focus visible, cibles ≥ 44px, états non portés par la couleur, `prefers-reduced-motion`.

---

## Décisions ouvertes

1. **URL langue** (#4) : toutes les langues préfixées (`/en/...`) ou défaut sans préfixe ? → recommandé : **toutes préfixées** (SEO).
2. **Vote** (#11) : entité de vote **séparée** ou extension de l'enum de réactions ? → recommandé : **séparée**.
3. **Modération** (#16) : que conserve-t-on de l'ancien dashboard côté admin (file « à relire », brouillons d'équipe) ?
4. **Suppression de messages** (#17) : suppression **définitive** ou **soft-delete** (masqué + audit) ? → recommandé : soft-delete + audit.
5. **Variantes de langue** (#14) : confirmer que la base translation-group existante couvre le besoin (sinon, lister les manques constatés à l'usage).
