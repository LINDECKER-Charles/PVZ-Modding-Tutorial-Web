# Brief design — Forum & Tutoriel (à destination de Claude Design)

> **But du fichier** : tout ce qu'il faut pour **designer** les sections **Forum** et **Tutoriel** du site, en cohérence totale avec la direction artistique existante, puis **proposer une vision plus ambitieuse** (« aller au-delà »).
> **À lire d'abord** : [`charte-graphique.md`](charte-graphique.md) — c'est la **source de vérité** (tokens, composants, voix, accessibilité). Ce brief ne la répète pas, il l'**applique** au forum et au tutoriel.
> **Annexes utiles** : [`forum-system.md`](../specs/forum-system.md), [`tutorial-system.md`](../specs/tutorial-system.md), [`i18n-system.md`](../specs/i18n-system.md), [`forum-ux-fixes.md`](../correctifs/forum-ux-fixes.md), [`forum-tutorial-fixes-v2.md`](../correctifs/forum-tutorial-fixes-v2.md), [`assets-a-generer.md`](assets-a-generer.md).

---

## 1. Contexte & contraintes

- **Stack** : Angular 20 (standalone, signals, OnPush), Tailwind + CSS partials (`src/styles/*.css`), SSR. i18n via `@ngx-translate` (8 langues : `zh-Hans, en, es, fr, vi, ja, ko, uk`). **Tout texte passe par des clés de traduction** — pas de texte en dur dans les maquettes livrées en HTML.
- **DA** : *PvZ Fusion* — « pelouse ensoleillée + énergie de fusion dorée ». Cartoon peint, contours épais, ombres « sticker », bois & parchemin, or de fusion yin-yang réservé aux actions/moments forts (loi **60/30/10**). Tokens dans `charte §14` (`:root` CSS prêt à l'emploi).
- **Assets** : pack d'icônes custom dans `public/assets/pvzf/` (sun, plant, brain, golden-bean, fusion-logo, book, paper, parchemin, panneau, ruban, gold-badge, silver-lock, check, warning, arrow, glove, coin, bubble, mascotte-*…) + liste de production dans `assets-a-generer.md`. **Privilégier ces assets** ; signaler ceux à générer.
- **Accessibilité = non négociable** (charte §12) : contraste AA, cibles ≥ 44px, focus visible, états non portés par la seule couleur, `prefers-reduced-motion`, navigation clavier complète.
- **Contenu = roi** : c'est un site de **documentation/tutoriels de modding** (C#, BepInEx, Lua…). La lisibilité de la prose et des **blocs de code** prime sur le décor.
- **Navigation** : ordre **Tutoriel avant Forum** (le tutoriel est la vitrine). URLs **préfixées par la langue** pour le SEO : `/{lang}/tutorial/…`, `/{lang}/forum/…` (cf. `i18n-system.md §10`).
- **Différenciateur produit** : la section Tutoriel repose sur une **bibliothèque de blocs préconçus** (callouts à mascotte) que l'auteur réutilise à foison — c'est l'élément le plus important à rendre **ergonomique et désirable** (cf. §4 et `tutorial-system.md §5`).

---

## 2. Ce qui existe déjà (à habiller / améliorer, pas à réinventer)

**Forum** (`components/forum/`) : `topic-list`, `topic-detail` (+ `reaction-bar`, `comment-thread`), `topic-editor`, `forum-category` (admin).
**Tutoriel** (`components/tutorial/`) : `curriculum` (sommaire des modules), `lesson-detail`, `lesson-editor`, `module-editor`.
**Partagé** : `shared/markdown-editor` (éditeur Markdown guidé : barre d'outils, onglets Écrire/Aperçu, raccourcis), `supporter-badge`.
**Rendu** : Markdown sécurisé (markdown-it + DOMPurify) + coloration Prism (thème aux tokens de la charte dans `styles/code.css`).

Les écrans fonctionnent mais sont **bruts** : le travail de design consiste à leur donner la DA PvZ, des états soignés, et un parcours fluide.

---

## 3. Écrans à designer — Forum

Pour **chaque** écran : prévoir les états **chargement / vide / erreur / succès**, les déclinaisons **mobile → desktop** (breakpoints charte : 480/768/1024/1280, sidebar repliée < 1024), et les **rôles** (anonyme, USER, MODDER, ADMIN).

1. **Liste des topics** (`topic-list`)
   - Cartes de topic en grille « rangées de pelouse » ; chaque carte : titre, extrait, auteur (avatar), catégorie, tags, compteurs (commentaires, réactions), badges (épinglé U+1F4CC, verrouillé U+1F512, résolu ✓, brouillon).
   - Barre de filtres : type (Question / Tutoriel), catégorie, tag, recherche, **tri** (Récent / Populaire / **Hot**), **filtre de langue** (pré-réglé sur la langue de l'utilisateur, option « Toutes »).
   - Onglet « Mes brouillons » (auteur).
   - **État vide** : mascotte + microcopy PvZ (« No mods here yet — let's grow one. »).
2. **Détail d'un topic** (`topic-detail`)
   - En-tête (badges, titre, méta auteur/date/vues, tags), actions conditionnelles (Éditer/Supprimer pour l'auteur, Publier pour un brouillon, Épingler/Verrouiller pour ADMIN).
   - Corps Markdown (`.markdown-body`), **extraits de code** en « blocs PvZ » : barre de titre bois + nom de fichier + **bouton Copier** (feedback « Copié »), fond sombre `#241B12`, coloration AA.
   - **Barre de réactions** (emojis ou icônes custom) — état actif visible (contour or), compteurs.
   - **Fil de commentaires** imbriqué (1 niveau), réactions par commentaire, marquage « réponse acceptée » (yin-yang/or) sur les questions.
3. **Éditeur de topic** (`topic-editor` + `markdown-editor`)
   - Formulaire guidé : titre, type (gating MODDER pour Tutoriel), catégorie, tags (chips), **éditeur Markdown** (barre d'outils + Écrire/Aperçu + modèles), gestion des extraits de code, choix langue, **Publier / Enregistrer en brouillon**.
   - Design de la **barre d'outils Markdown** avec icônes PvZ, et des **onglets Écrire/Aperçu** sur mobile.

---

## 4. Écrans à designer — Tutoriel

Hiérarchie : **cursus global → Modules (ordonnés) → Mini-cours (ordonnés)**. Voir `tutorial-system.md`.

1. **Cursus / sommaire** (`curriculum`)
   - Vue d'ensemble façon « almanach » / progression de pelouse : modules en sections, mini-cours en sous-éléments. Idéal pour la grammaire **Argent → Or** (à faire / complété) et le fil yin-yang.
   - Sidebar de navigation persistante (sommaire), repliée < 1024.
2. **Mini-cours** (`lesson-detail`)
   - Lecture confortable (colonne ≤ 760px), fil d'Ariane, méta (auteur, durée de lecture), navigation **Précédent / Suivant**.
   - **Contenu en blocs** (cf. `tutorial-system.md §5`) : blocs **Markdown**, **Code** (mêmes blocs PvZ que le forum), **Vidéo** (embed 16:9), et surtout les **blocs préconçus / callouts** (le différenciateur).
   - **Designer le catalogue de callouts** — chaque variante a une mascotte/icône et une couleur de la charte. C'est ici que la DA brille. Variantes : Objectifs (`panneau`), Prérequis (`silver-lock`), Étapes (`arrow`), **Astuce** (`mascotte-protips`), **Idée** (`mascotte-thinking`), Note (`book`), **Attention** (`mascotte-warning`), **Piège/Danger** (`goodzombies`/mascotte erreur Nouveau), Exemple (`bubble`), Lore/Almanach (`parchemin`), **Récap/Bravo** (`gold-badge`/mascotte cheer Nouveau). Soigner pastille, liseré, fond, et l'option « mascotte pleine » (64–96px) pour Astuce/Récap.
3. **Éditeurs** (`module-editor`, `lesson-editor`)
   - `module-editor` : créer/éditer un module, réordonner les modules (drag-and-drop) et leurs mini-cours.
   - `lesson-editor` : **éditeur de blocs en drag-and-drop** — ajouter/retirer/réorganiser des blocs, poignée de glisse (icône PvZ), boutons **Monter/Descendre** accessibles, état « brouillon/publié ».
   - **Palette de blocs préconçus** (pièce maîtresse) : un sélecteur visuel listant tous les callouts (avec leur mascotte), regroupés par familles (Structure · Pédagogie · Alerte · Média · Lore), insérables en un clic et pré-remplis. À designer pour donner envie d'écrire et d'en abuser.
   - Réservé MODDER+ ; design des états « réservé aux modeurs » et de la prévisualisation live (rendu réel des callouts).

---

## 5. Composants transverses à spécifier

- **Blocs préconçus (callouts)** : système visuel complet — gabarit commun (pastille mascotte/icône, `Heading` optionnel, corps Markdown), déclinaisons par variante (couleur + icône + ton), versions compacte (icône) et riche (mascotte pleine). Penser cohérence entre toutes les variantes (cf. `tutorial-system.md §5.2`).
- **Barre de réactions** : variantes emoji **et** icônes custom PvZ (mapping dans `forum-ux-fixes.md §2`), états (par moi / pas réagi / 0), tailles tactiles, focus.
- **Bloc de code** : barre de titre bois, langage, copier, scroll horizontal accessible, numérotation de lignes (option).
- **Bloc vidéo** : cadre 16:9, titre, vignette/lecture, providers YouTube/Vimeo.
- **Éditeur Markdown** (`markdown-editor`) : barre d'outils, onglets, aide repliable, modèles.
- **Badges & états** : épinglé, verrouillé, résolu, brouillon, archivé, « réservé MODDER », progression Argent→Or.
- **Sélecteur de langue** (switcher i18n) + **filtre de langue** des listes.
- **États vides / 404 / erreurs** : mascotte + microcopy PvZ (voix charte §10).
- **Skeletons de chargement** cohérents (cartes, détail, cursus).

---

## 6. Direction & exigences de design

- **Appliquer les tokens** de `charte §14` (couleurs, typo Luckiest Guy/Fredoka/Nunito/JetBrains Mono, rayons, ombres sticker, easings rebond). Ne pas introduire de nouvelles couleurs hors palette.
- **60/30/10** : fonds clairs (parchemin/crème) ≫ verts de structure ≫ or d'action. Rouge zombie < 5 %, sémantique.
- **Micro-interactions** charte §11 (rebond au survol, soleil pulsant, transition de fusion), toujours sous `prefers-reduced-motion`.
- **Mobile-first**, puis montée en largeur ; sidebars repliables ; barres d'outils adaptatives.
- **Livrables attendus** : maquettes (HTML/CSS aux tokens, ou specs détaillées) par écran avec tous les états, + notes responsive + notes a11y (contrastes vérifiés, ordre de focus, libellés ARIA). Idéalement, proposer les ajouts au design system (`styles/*.css`) plutôt que du CSS ad hoc.

---

## 7. Aller plus loin (vision — propositions bienvenues)

Une fois les écrans de base solides, **pousser vers quelque chose de plus complet**. Pistes à explorer/chiffrer côté design :

- **Progression & gamification PvZ** : suivi de complétion des mini-cours (Argent→Or, yin-yang), barre d'avancement du cursus, badges « cursus terminé », « pro-tip » Golden Bean — en cohérence avec la DA, sans nuire à la clarté doc.
- **Parcours d'apprentissage** : prérequis entre modules, « prochaine étape recommandée », reprise « là où vous en étiez ».
- **Découverte** : recherche unifiée forum+tutoriel, page de tags, sujets « Hot », sujets liés à un mini-cours (« Discuter de ce cours » → topic).
- **Lecture enrichie** : sommaire interne (TOC) des mini-cours longs, ancres de section, « copier le lien de la section », mode lecture.
- **Contribution** : tableau de bord MODDER (brouillons, à relire), revue éditoriale, historique de versions d'un mini-cours.
- **Multilingue avancé** : sélecteur « ce contenu en FR/EN/ES » (groupes de traduction), bandeau « pas encore traduit, voici la version EN ».
- **Vidéo & média** : galeries d'images, GIF de démonstration de mod, avant/après « fusion » (slider).
- **Communauté** : profils contributeurs, réputation issue des réactions, mise en avant des meilleurs tutos.

Pour chaque piste, indiquer l'impact UX, la complexité, et si ça nécessite du back (souvent oui → à recroiser avec les docs d'archi).

---

## 8. Garde-fous

- **i18n** : tout texte = clé ; prévoir l'expansion (allemand/long mots), le RTL non requis (aucune des 8 langues n'est RTL) mais penser aux scripts CJK (zh/ja/ko) pour la typo.
- **Sécurité de rendu** : le contenu utilisateur est du Markdown sanitizé ; les vidéos = providers en allowlist. Ne pas proposer de design impliquant du HTML brut utilisateur.
- **Performance** : assets PNG compressés, `loading="lazy"`, pas d'animation lourde au scroll sur mobile.
- **Légal** : assets originaux inspirés (pas de sprites officiels PopCap/EA), mention « Fan project — non affilié » en footer.
```
