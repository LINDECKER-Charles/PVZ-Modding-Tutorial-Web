# Plan d'implémentation — Forum & Tutoriel (reste à faire)

> **But du fichier** : plan d'exécution **haut niveau** de tout ce qui n'est pas encore implémenté pour rendre **Forum** et **Tutoriel** vraiment bons — en combinant les specs restées **à la racine de `Docs/`** ([`forum-ux-fixes.md`](../correctifs/forum-ux-fixes.md), [`forum-tutorial-fixes-v2.md`](../correctifs/forum-tutorial-fixes-v2.md), [`design-brief-forum-tutorial.md`](../design/design-brief-forum-tutorial.md)) avec les **nouvelles maquettes** de `design/app/` (`data.js`, `tutorial.jsx`, `lesson.jsx`, `lesson-editor.jsx`, `discovery.jsx`, `components.jsx`, `forum.jsx`, `forum-editor.jsx`).
> **Périmètre** : complet (cœur MVP **+** vision « aller plus loin »).
> **Niveau** : objectifs, ordre d'exécution, checklists. Pas d'extraits de code — voir les docs sources pour le détail.
> **Cible** : `back-pvzf-modding` (ASP.NET Core) + `front-pvzf-modding` (Angular 20, standalone, signals, `@angular/cdk` présent). DA = charte graphique (tokens, voix, a11y) = source de vérité.
> **Dernière maj** : 2026-06-08.

---

## 0. État des lieux

**Déjà implémenté** (à ne pas refaire) :

- Le **bug de build** (guillemets typographiques `‘ ’` dans les `.ts`) est **corrigé** — `markdown-editor.ts`, `reaction-bar.ts`, `friend-list.ts` compilent.
- L'**éditeur Markdown guidé** (`shared/markdown-editor`) existe : barre d'outils, onglets Écrire/Aperçu.
- Les **réactions** utilisent déjà les **icônes custom PvZ** (pas d'emojis Unicode), avec a11y.
- Le **bouton « Copier »** sur les extraits de code existe (feedback « Copié »).
- Le **brouillon** est consultable/éditable par son auteur (gating auteur + ADMIN) ; `TopicQuery` porte `mine` + `status` (onglet « Mes brouillons » câblable).

**Reste à faire** (objet de ce plan) :

| Lot | Sujet | Source |
|---|---|---|
| **A** | Forum — ranking « Hot » + remontée par activité, filtre de langue, polish drafts | `v2 §3`, maquettes `forum.jsx` |
| **B** | Tutoriel — contenu en **blocs** (Markdown / Code / Vidéo) + éditeur drag-and-drop | `v2 §4`, `lesson*.jsx` |
| **C** | **Système de callouts** (blocs préconçus à mascotte) — *le différenciateur* | `design-brief §4–5`, `data.js`, `components.jsx` |
| **D** | Vision — gamification Silver→Gold, lecture enrichie, **Discovery** unifiée | `design-brief §7`, `tutorial.jsx`, `lesson.jsx`, `discovery.jsx` |
| **E** | Garde-fous transverses (i18n, a11y, sécurité, perf, garde-fou build) | toutes les docs |

**Ordre recommandé** : E (garde-fous rapides) → A → B → C → D. B est prérequis de C (les callouts sont un type de bloc) ; C et D donnent la valeur produit.

---

## 1. Lot A — Forum : finir & solidifier

### A1. Remontée des topics (ranking)
**Objectif** : toute interaction (commentaire, réaction) fait **remonter** un sujet, et un tri **« Hot »** met en avant les sujets chauds sans figer les vieux.

À faire :
- **Backend** : ajouter `LastActivityAt` à l'entité `Topic` (+ index `(Status, LastActivityAt)`), migration `AddTopicLastActivity` avec backfill (`COALESCE(UpdatedAt, CreatedAt)`). Mettre à jour `LastActivityAt` à chaque **commentaire** (`CommentService`) et **réaction** (`ReactionService`).
- **Backend** : ajouter le tri `Hot` à `TopicSort` (score pondéré amorti : `(reactions·2 + comments·3) / (heures + 2)^1.5`), pinned toujours en tête.
- **Front** : étendre `TopicSort` dans `forum.model.ts` ; segment de tri **Récent / Populaire / U+1F525 Hot** dans `topic-list`.

Checklist : réagir/commenter remonte le sujet en tri « Récent » ; « Hot » classe correctement ; pinned en tête ; anti-abus (1 réaction/user/cible/type déjà garanti).

### A2. Filtre de langue & onglets de liste
**Objectif** : aligner `topic-list` sur la maquette `forum.jsx`.

À faire :
- **Filtre de langue** des listes (préréglé sur la langue courante, option « Toutes »).
- **Segment de type** (Tout / U+2753 Questions / U+1F4D8 Tutoriels) + **dropdown catégorie**.
- **Onglet « Mes brouillons »** (compteur) branché sur `?mine=true&status=draft`.
- États **chargement / vide / erreur** soignés (skeletons cartes, mascotte + microcopy PvZ pour le vide).

### A3. Détail & composition (polish)
- **Réponse acceptée** (yin-yang/or) sur les questions : action MODDER+/auteur, badge « Accepted answer ».
- **Réactions** : vérifier mapping/jeu d'icônes par rapport à `data.js` (`sun`, `golden-bean`, `plant`, …) ; ajouter un type = **migration enum** (sinon re-mapper l'existant).
- **Éditeur de topic** (`forum-editor.jsx`) : confirmer barre d'outils, **modèles** pré-remplis (squelette Question / Tutoriel), chips de tags (max 6 + tags populaires), gating type Tutoriel = MODDER+.

> **Décision** : élargir le jeu de réactions = migration backend de `ReactionType`. Par défaut, on **re-mappe les 6 existants** (front only).

---

## 2. Lot B — Tutoriel : contenu en blocs

### B1. Modèle de données `ContentBlock`
**Objectif** : passer d'une `Lesson` à **un seul `BodyMarkdown`** vers une **suite de blocs ordonnés**.

À faire :
- **Backend** : entité `ContentBlock` (discriminateur `Type` + colonnes nullables par type), FK `LessonId` **cascade**, enum `snake_case`, index `(LessonId, Order)`.
- **Types de blocs** : `markdown`, `code` (langage/fichier/code), `video` (url/provider/titre). *(Le type `callout` est ajouté au Lot C.)*
- **Migration `AddLessonContentBlocks`** : créer la table, **migrer l'existant** (`BodyMarkdown` non vide → bloc `markdown` à `Order=0`), puis déprécier `BodyMarkdown`.
- **API/Service** : DTOs `ContentBlockDto`/`ContentBlockInput` ; **sauvegarde atomique** (la requête porte la liste ordonnée complète, le service reconstruit) ; validation par type (whitelist langages alignée Prism, provider vidéo en allowlist, ≤ ~100 blocs).

### B2. Rendu du mini-cours (`lesson-detail`)
- Rendre les blocs **dans l'ordre** : `markdown` (`.markdown-body` sanitizé), `code` (bloc PvZ avec copier, cf. existant), `video`.
- **Vidéo = sécurité** : jamais d'iframe arbitraire. Valider le provider (**YouTube/Vimeo**), extraire l'ID, construire l'URL d'embed canonique (`youtube-nocookie`, `player.vimeo`), `iframe` `loading="lazy"` + `title` obligatoire + sandbox.

### B3. Éditeur de blocs drag-and-drop (« Studio »)
**Objectif** : `lesson-editor` = composition par blocs réordonnables (maquette `lesson-editor.jsx`).

À faire :
- **`@angular/cdk/drag-drop`** : `cdkDropList` + `cdkDrag`, poignée `cdkDragHandle` (icône `glove`/`cursor`), recalcul des `order` au drop.
- **A11y du DnD** (clavier limité) : en plus, **boutons Monter/Descendre** par bloc (`aria-label`), région `aria-live` (« Bloc déplacé en position N »), pas de piège de focus.
- Édition par type : `markdown` réutilise `markdown-editor` ; `code` = mêmes champs que les snippets forum ; `video` = URL + aperçu.
- Bouton **« + Ajouter un bloc »** → menu Markdown / Code / Vidéo (et callouts au Lot C).
- **Gating MODDER+** : état « réservé aux modeurs » + « Prévisualiser en MODDER », prévisualisation live (rendu réel).

Checklist B : blocs réordonnables souris **et** clavier ; vidéo en embed sûr (allowlist) ; rendu identique éditeur/lecture ; migration de l'existant OK.

---

## 3. Lot C — Système de callouts (le différenciateur)

### C1. Catalogue de callouts
**Objectif** : une **bibliothèque de blocs préconçus** réutilisables, regroupés par **familles** (`data.js`).

Familles & variantes (source `design/app/data.js`) :
- **Structure** : Objectifs (`panneau`), Prérequis (`silver-lock`), Étapes (`arrow`).
- **Pédagogie** : Pro-tip (`mascotte-protips`), Idée (`mascotte-thinking`), Note (`book`), Exemple (`bubble`).
- **Alerte** : Attention (`mascotte-warning`), Danger/Piège (`goodzombies`).
- **Lore** : Lore/Almanach (`parchemin`), Récap/Bravo (`gold-badge` + mascotte).
- **Média** : géré comme blocs `code`/`video` (Lot B), pas comme callout.

Chaque variante porte : `id`, famille, nom, **icône**, `kind` (`icon` | `mascot`), couleurs (accent/fond/bordure aux **tokens charte**), heading par défaut, `tone` (un mot), corps Markdown d'exemple.

### C2. Composant `Callout` (rendu)
- **Gabarit commun** : pastille (icône ronde) ou **mascotte pleine** (64–96px), `tone`, `heading` optionnel, corps Markdown sanitizé (code-aware).
- **Deux modes** : `rich` (mascotte pleine, pour Pro-tip / Récap) vs **compact** (pastille + nom + tone, sans corps — pour la palette et l'aperçu éditeur).
- **DA & a11y** : couleurs **dans la palette charte** uniquement, contraste AA, états non portés par la seule couleur, `prefers-reduced-motion`, `alt=""` sur images décoratives.
- **i18n** : heading/tone/corps = **clés de traduction** (pas de texte en dur).

### C3. Intégration éditeur — palette de blocs préconçus
**Objectif** : pièce maîtresse de `lesson-editor` — donner envie d'en abuser.

À faire :
- Ajouter le type de bloc **`callout`** au modèle `ContentBlock` (`CalloutVariant` + `heading` + `markdown`), migration associée.
- **Palette** (accordéon par famille) : items visuels (icône + nom), **insertion en un clic pré-remplie** (heading + corps modèle), drag-vers-canvas.
- Aperçu live du callout réel dans le canvas.

### C4. Page « Block library » (catalogue public)
**Objectif** : vitrine navigable de tous les callouts (maquette `CalloutCatalog` dans `tutorial.jsx`).

À faire :
- Route `/{lang}/tutorial/blocks` (ou équivalent), regroupement par famille, toggles **rich/compact** pour montrer les rendus, bouton « Utiliser dans l'éditeur → ».
- Bloc Média présenté à part (Code / Vidéo).

Checklist C : 11 variantes rendues fidèlement (rich + compact) ; palette insère un bloc pré-rempli ; tous textes via clés i18n ; contrastes AA vérifiés sur chaque variante.

---

## 4. Lot D — Vision : gamification, lecture enrichie, Discovery

### D1. Progression Silver→Gold
**Objectif** : suivi de complétion des mini-cours (maquette `Curriculum`).

À faire :
- **Backend** : suivi de progression **par utilisateur** (table `LessonProgress` : user × lesson × état done/seen), endpoints lecture/maj. États de leçon : `done` / `current` / `locked` (prérequis d'ordre).
- **Front** : `curriculum` = almanach : carte **Progression** (`ProgBar` %, compteur done/total, widget **ArgentOr** Setup→Build→Ship), carte **Reprendre** (« là où vous en étiez » + « Sauter »), modules avec badges de complétion, sidebar TOC repliable < 1024.
- **Leçon** : bouton **« ✓ Marquer terminé »** → déverrouille la suivante.

> **Décision** : la progression par utilisateur nécessite **auth + nouvelles tables**. Alternative MVP sans back : progression locale (non synchronisée). À trancher.

### D2. Lecture enrichie (`lesson-detail`)
- **TOC interne** (« Sur cette page ») avec ancres de section sur les `h2`, scroll/anchor.
- **Méta** : auteur + rôle, durée de lecture, difficulté (suns), dernière maj.
- **Navigation Précédent / Suivant** (cartes).
- **« Discuter ce cours »** → topic forum lié (pont tutoriel ↔ forum), compteur de modeurs.

### D3. Discovery — recherche unifiée
**Objectif** : recherche **forum + tutoriel** (maquette `discovery.jsx`).

À faire :
- Route `/{lang}/search`, **barre de recherche** (clear), **filtre de scope** (Tout / U+1F4D8 Tutoriel / U+1FAA7 Forum).
- **Hot strip** (sujets chauds, réutilise A1) quand pas de requête.
- **Résultats** : leçons (avec état done/current/locked) + cartes topics ; **nuage de tags** (tailles variables) cliquable ; état « aucun résultat » (mascotte + « Ask the community » → `forum/new`).
- **Backend** : endpoint de recherche unifiée (titres leçons + titres/tags topics), respect du filtre de langue.

### D4. Pistes complémentaires (à chiffrer, optionnelles)
Multilingue avancé (« ce contenu en FR/EN/ES », bandeau « pas encore traduit ») ; tableau de bord MODDER (brouillons, à relire, historique de versions) ; profils contributeurs & réputation issue des réactions ; médias (galeries, GIF, slider avant/après « fusion »). Pour chacune : impact UX, complexité, besoin back.

---

## 5. Lot E — Garde-fous transverses (à traiter en continu)

- **Garde-fou build** (préventif, le bug est corrigé mais pas la cause) : `.editorconfig` à la racine, désactivation des smart quotes, règle ESLint interdisant `[‘’“”]` dans les `.ts`, **gate CI** lançant `ng build` et bloquant la PR si échec.
- **i18n** : tout texte = **clé** (8 langues `zh-Hans, en, es, fr, vi, ja, ko, uk`), prévoir l'expansion et les scripts CJK ; URLs **préfixées langue** (`/{lang}/tutorial/…`, `/{lang}/forum/…`).
- **A11y (non négociable, charte §12)** : contraste AA (prose, boutons or, **chaque couleur de syntaxe** sur `#241B12`), cibles ≥ 44px, focus visible (jamais `outline:none` nu), états non portés par la couleur seule, `prefers-reduced-motion`, navigation clavier complète, libellés ARIA.
- **Sécurité de rendu** : Markdown sanitizé (markdown-it `html:false` + DOMPurify), **jamais** de HTML brut utilisateur ; vidéos = providers **allowlist** uniquement.
- **Performance** : assets PNG compressés, `loading="lazy"`, pas d'animation lourde au scroll mobile, dimensions fixes (anti layout-shift).
- **DA & légal** : tokens charte (couleurs, typo Luckiest Guy/Fredoka/Nunito/JetBrains Mono, ombres sticker, easings rebond), règle **60/30/10**, or réservé aux moments forts ; footer « Fan project — non affilié ».

---

## 6. Ordre d'exécution & checklist maître

1. **E** — garde-fous build/CI + rappel i18n/a11y (rapide, protège le reste).
2. **A1** — `LastActivityAt` + bump + tri Hot. → **A2/A3** filtre langue, drafts, accepted answer.
3. **B1** — `ContentBlock` (modèle + migration + API). → **B2** rendu leçon → **B3** éditeur DnD.
4. **C1/C2** — catalogue + composant `Callout`. → **C3** palette éditeur → **C4** page Block library.
5. **D1** progression → **D2** lecture enrichie → **D3** Discovery → **D4** (optionnel).

**Checklist de sortie**
- [ ] `ng build` vert ; gate CI active ; aucun guillemet typographique dans `src/**/*.ts`.
- [ ] Forum : réagir/commenter remonte le topic ; tri Récent/Populaire/Hot ; filtre langue ; « Mes brouillons » ; réponse acceptée.
- [ ] Tutoriel : leçons en blocs (md/code/vidéo) réordonnables souris **et** clavier ; vidéo embed sûr (allowlist) ; migration de l'existant OK.
- [ ] Callouts : 11 variantes rendues (rich + compact) ; palette insère un bloc pré-rempli ; page Block library ; tout en clés i18n.
- [ ] Vision : progression Silver→Gold ; TOC + prev/next + « discuter ce cours » ; Discovery unifiée (scope, hot, tags, vide).
- [ ] Transverse : contraste AA partout ; cibles ≥ 44px ; focus visible ; `prefers-reduced-motion` ; URLs préfixées langue.

---

## 7. Décisions ouvertes (à trancher avant/pendant l'implémentation)

1. **Réactions** : se contenter de re-mapper les 6 types existants (front only) ou **migrer l'enum** pour en ajouter ? → défaut : re-mapper.
2. **Brouillons** : visibles par les **MODDER** ou uniquement **auteur + ADMIN** ? → défaut : auteur + ADMIN.
3. **Progression** : suivi **par utilisateur en base** (auth requis, nouvelles tables) ou progression **locale** non synchronisée en MVP ? → à confirmer.
4. **Callouts** : implémentés comme **type de `ContentBlock`** (recommandé, cohérent éditeur) — confirmer plutôt qu'un système Markdown parallèle.
5. **Discovery** : recherche **backend dédiée** ou filtrage **front** sur listes déjà chargées en première itération ?
