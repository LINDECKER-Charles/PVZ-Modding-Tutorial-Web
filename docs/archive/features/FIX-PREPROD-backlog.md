# FIX-PREPROD — Dernier lot de correctifs avant pré-prod

> Bloc de tâches **à part**, à traiter comme une feature avant de passer en pré-prod (avant les items 07→10 et la phase de tests). Chaque entrée est groupée par domaine et porte un identifiant `PP-*`.
>
> **Ce document est l'index du lot.** Chaque `PP-*` dispose d'une **fiche d'implémentation détaillée** dédiée (plan, étapes back/front, endpoints, migration), à donner telle quelle à Claude Code — liens dans le récapitulatif en bas et sous chaque entrée.
>
> Réf. : [plan global](../PLAN-IMPLEMENTATION-GLOBAL.md) · [diagramme](../diagramme-dependances.md) · [FIX-backlog (lot précédent)](./FIX-backlog.md)

## Principe directeur (rappel, non négociable)

Avant de cocher : **propre, ergonomique, charté, sans émoji** (SVG `currentColor` ou sprites `assets/pvzf/*.png`), **i18n** (aucun texte en dur), **a11y** (focus, labels, clavier), **feedback** clair sur chaque échec. Réutiliser les composants partagés ([24](./24-design-system-composants-partages.md)).

---

## Responsive

### PP-R1 · Barre de nav non responsive + revue du layout

**Symptôme** : la barre de navigation ne s'adapte pas à toutes les tailles d'écran ; à force d'ajouts, certaines largeurs cassent l'affichage.

**Zones** : `front/src/app/components/misc/nav-bar/`, `front/src/app/components/misc/nav-menu/` (+ styles globaux de layout).

**Correction** :
- Reprendre le layout de la nav avec **le plus de breakpoints utiles possible** (mobile, tablette, petit desktop, large) ; viser un rendu correct à **toute** largeur (tester aussi les paliers intermédiaires problématiques, pas seulement les breakpoints standards).
- Vérifier qu'aucun élément ne déborde / ne se chevauche / ne force de scroll horizontal ; prévoir un repli (menu burger / regroupement) quand l'espace manque.
- Revoir le conteneur global si des ajouts récents ont rigidifié la mise en page.

**Acceptation** : aucune casse d'affichage de la nav (ni overflow, ni chevauchement) sur l'ensemble du spectre de largeurs ; menu utilisable au clavier. Recoupe [22 Vérif responsive](./22-test-responsive.md).

---

## Global

### PP-G1 · Refonte de la gestion des langues (interface vs filtrage) + persistance des filtres

**Symptôme** : la langue d'interface a été **corrélée à tort** à d'autres systèmes (notamment le filtrage de contenu).

**Zones** : `front/src/app/services/core/language.ts`, `front/src/app/components/misc/language-switcher/`, `front/src/app/services/request/i18n/i18n.service.ts`, et tous les composants à filtres (forum, tutoriel…).

**Comportement cible** :
1. **Première connexion** → détecter la langue de l'utilisateur et l'**enregistrer côté client**. À chaque changement via le sélecteur, **réenregistrer**.
2. Cette langue (celle de la nav) est **uniquement la langue d'interface** du site. Elle ne pilote plus rien d'autre.
3. **Filtrage** : valeur par défaut = la langue **détectée à la première connexion**, puis **découplée** de la langue d'interface (changer l'interface ne change plus le filtre).
4. **Tous les filtres / réglages** utilisateur sont **persistés en `localStorage`** (et restaurés au chargement).

**Points d'attention** : SSR (pas d'accès `localStorage` au rendu serveur → garde côté navigateur) ; migration douce des préférences existantes. Recoupe [06 Multilingue](./06-tutoriels-multilingues.md), [10 Check i18n](./10-preprod-check-i18n.md) et le diagnostic i18n (`admin/dev-test/lang-detection-test`).

**Acceptation** : changer l'interface n'altère plus les filtres ; le filtre de langue garde son défaut initial et se mémorise ; tous les filtres survivent à un rechargement.

---

## Forum

### PP-F1 · Affichage Brouillons / Questions buggé → séparation stricte

**Symptôme** : le bascule brouillon/question affiche mal le contenu.

**Zone** : `front/src/app/components/forum/topic-list/` (+ filtre côté requête).

**Correction** : comportement net — clic sur **« Brouillons »** → afficher **uniquement les brouillons de l'utilisateur courant** ; clic sur **« Questions »** → afficher **uniquement les questions** (publiées). Pas de mélange, pas d'état ambigu.

**Acceptation** : les deux vues sont mutuellement exclusives et correctes ; un brouillon n'apparaît jamais dans « Questions » et inversement.

### PP-F2 · Upvote / downvote des commentaires dans les questions

**Demande** : pouvoir up/down-voter un **commentaire** d'une question (en plus des réactions existantes).

**Zones** : *Back* — endpoints de vote sur commentaire (réutiliser le système de réactions existant `ReactionController` si possible) ; *Front* — `components/forum/topic-detail/comment-thread/`.

**Correction** : ajouter les contrôles up/down avec score agrégé, état « mon vote », bascule/retrait du vote, sécurité serveur + `RateLimit`. Réutiliser le modèle de réactions plutôt que d'en créer un parallèle.

**Acceptation** : un utilisateur connecté vote/dévote un commentaire ; le score et l'état persistent ; non connecté → invitation à se connecter (feedback clair).

---

## Tutoriel

### PP-T1 · Boutons sans style sur `/<lang>/tutorial`

**Symptôme** : les boutons « Passer », « ↕ Réorganiser », « Bibliothèque de blocs », « Importer un module » n'ont pas de style.

**Zone** : `front/src/app/components/tutorial/curriculum/curriculum.html` (boutons `tutorial.progress.skip`, `tutorial.curriculum.reorderStart/Done`, `tutorial.curriculum.blockLibrary`, `tutorial.transfer.import`) et le CSS associé.

**Correction** : appliquer la charte aux classes `btn`/`btn-ghost`/`btn-primary` sur cette page (vérifier que les styles de bouton sont bien importés/portés ici) ; états hover/focus/disabled cohérents ; pas d'émoji (le `↕` glyphe neutre est toléré, sinon SVG).

**Acceptation** : les 4 boutons sont stylés comme le reste du site, en clair et sombre, focus visible.

### PP-T2 · Redirection après création d'un module en brouillon

**Symptôme** : après création d'un module brouillon, redirection vers `/<lang>/tutorial`.

**Zone** : `front/src/app/components/tutorial/module-editor/`.

**Correction** : rediriger vers **`/<lang>/tutorial/module/<slug-du-module>`** (page détail du module créé). Recoupe [FIX-5](./FIX-backlog.md) (détail module rendu accessible) et [28 Détail module](./28-page-detail-module.md).

**Acceptation** : la création d'un brouillon mène directement à la page détail du module.

### PP-T3 · ~~Refonte du modèle de traduction (langue portée par le mini-cours)~~ — OBSOLÈTE

> ⚠️ **Remplacée par la [feature 37 · Traduction de module par copie liée](./37-traduction-module-par-copie.md)** (modèle mono-langue par module : une traduction = copie liée en brouillon). La description ci-dessous n'est plus retenue.

**Demande** : le système de traduction au niveau **module** n'est pas pratique. Inverser le modèle.

**Comportement cible** :
- La langue n'est **plus définie sur le module** mais sur le **mini-cours (leçon)**.
- Le **module agrège** simplement les langues présentes dans ses mini-cours (pour savoir quelles langues il couvre).
- Chaque mini-cours reçoit un bouton **« Traduire »** : il **duplique** le mini-cours dans une autre langue, le moddeur n'a plus qu'à traduire/adapter le contenu.

**Implication DB / back** : faire **évoluer le schéma** (déplacer l'attribut langue Module → Leçon, lier les versions traduites d'un mini-cours, dériver les langues du module). Migration EF + adaptation des services/DTO tutoriel. Impacte l'**export/import JSON** ([14](./14-export-import-module-json.md)) : revoir le format en conséquence.

**Zones** : *Back* — entités `Module`/`Lesson` (`Domain/Entities/...`), services tutoriel, migration ; *Front* — `module-editor`, `lesson-editor`, `module-detail`, switcher de traduction.

**Acceptation** : on traduit un mini-cours via « Traduire » (duplication) ; le module liste automatiquement les langues de ses mini-cours ; migration appliquée sans perte ; export/import cohérent avec le nouveau modèle. Recoupe [06](./06-tutoriels-multilingues.md), [14](./14-export-import-module-json.md), [29](./29-refonte-editeur-lecon.md).

### PP-T4 · Bibliothèque de blocs sticky en édition/création

**Demande** : rendre la **bibliothèque de blocs sticky** pour qu'elle suive le scroll sur les longs tutoriels.

**Zone** : `front/src/app/components/tutorial/lesson-editor/` (+ `block-library`).

**Note** : recoupe la [feature 15 « palette de blocs sticky »](./15-editeur-menu-blocs-sticky.md) marquée faite et la [29](./29-refonte-editeur-lecon.md) — **à re-vérifier**, le sticky n'est pas (ou plus) effectif. Traiter ici la régression / complétion.

**Acceptation** : sur un tuto long, la palette reste visible et accessible pendant le scroll, sans casser le layout responsive (cf. PP-R1).

---

## Messagerie

### PP-M1 · Indicateur de chargement à l'envoi d'images

**Symptôme** : aucun retour visuel pendant l'upload d'une image en MP.

**Zones** : `front/src/app/components/user/messaging/`, `services/user/messaging-store.service.ts`.

**Correction** : afficher un **état de chargement** (spinner / placeholder de bulle) pendant l'upload, jusqu'à confirmation ; gérer l'échec avec message clair + possibilité de réessayer. Recoupe [16 Photos en MP](./16-photos-messages-prives.md) et [30 Refonte messagerie](./30-refonte-messagerie.md).

**Acceptation** : l'utilisateur voit clairement que l'image est en cours d'envoi ; succès et échec donnent un feedback explicite.

---

## Photo de profil

### PP-P1 · PDP manquante à plusieurs endroits

**Symptôme** :
- **Tutoriels** : image de PDP **cassée** (ne s'affiche pas).
- **Profil public utilisateur** : on voit la **première lettre** (fallback initiale) au lieu de la vraie PDP.

**Zones** : `front/src/app/components/shared/avatar/avatar.component.ts` (fallback initiale ligne ~63), `components/user/public-profile/`, et l'affichage auteur dans les composants tutoriel (`lesson-detail`, `module-detail`).

**Cause probable** : URL d'avatar mal résolue (slug/chemin) → l'`<img>` échoue → bascule sur l'initiale ; ou la PDP n'est pas passée au composant `app-avatar` à ces endroits.

**Correction** : fiabiliser la résolution d'URL d'avatar (`avatarUrlForSlug`) et s'assurer que le composant reçoit bien la source ; vérifier le service statique des images (cf. [FIX-1](./FIX-backlog.md)). Le fallback initiale ne doit s'afficher **que** si l'utilisateur n'a réellement pas de PDP. Recoupe [18 Avatars](./18-avatars-formats-alternatifs.md).

**Acceptation** : la vraie PDP s'affiche dans les tutoriels et sur le profil public ; l'initiale n'apparaît que pour les comptes sans photo.

---

## Interactions sociales

### PP-S1 · Profil privé : message clair (≠ inexistant)

**Symptôme** : cliquer sur un pseudo menant à un **profil privé** affiche un message du type « possiblement inexistant ».

**Zone** : `front/src/app/components/user/public-profile/` (le composant ne gère qu'un état `notFound` → `profile.publicProfile.notFoundTitle`, qui mélange « privé » et « introuvable »).

**Correction** : distinguer les deux cas — afficher explicitement **« Ce profil est privé »** (nouvelle clé i18n + état dédié) quand l'accès est refusé pour cause de confidentialité, distinct de « profil introuvable ». S'appuyer sur le statut/erreur renvoyé par l'API (403 privé vs 404 introuvable).

**Acceptation** : un profil privé affiche un message « profil privé » sans ambiguïté ; un slug inexistant garde « introuvable ».

### PP-S2 · Pseudos cliquables vers le profil public

**Demande** : pouvoir cliquer sur les pseudos utilisateur à ces endroits :
- **Cards de la liste des questions** (`components/forum/topic-card/topic-card.html` : le nom auteur ligne ~78 n'est pas un lien ; seul l'avatar l'est).
- **Dans un tutoriel**, là où l'utilisateur a son pseudo (`components/tutorial/lesson-detail/`, `module-detail`).

**Correction** : rendre le pseudo cliquable (lien vers `/<lang>/profil/<slug>` public) partout où il est affiché, de façon cohérente avec l'avatar déjà lié ; états focus/hover ; aller vers PP-S1 si le profil est privé.

**Acceptation** : les pseudos sont des liens vers le profil public aux endroits listés ; navigation clavier OK.

---

## Récapitulatif

| # | Fix | Domaine | Type | Priorité | Fiche |
|---|-----|---------|------|----------|-------|
| PP-R1 | Nav bar responsive + revue layout (max breakpoints) | Responsive | front | haute | [fiche](./PP-R1-navbar-responsive.md) |
| PP-G1 | Langues : interface ≠ filtrage + persistance filtres localStorage | Global | front | haute | [fiche](./PP-G1-gestion-langues-filtres.md) |
| PP-F1 | Brouillons/Questions : séparation stricte de l'affichage | Forum | front (+back filtre) | moyenne | [fiche](./PP-F1-forum-brouillons-questions.md) |
| PP-F2 | Upvote/downvote des commentaires | Forum | back+front | moyenne | [fiche](./PP-F2-vote-commentaires.md) |
| PP-T1 | Boutons sans style sur `/tutorial` | Tutoriel | front | basse | [fiche](./PP-T1-tutorial-boutons-style.md) |
| PP-T2 | Redirection création brouillon → détail module | Tutoriel | front | basse | [fiche](./PP-T2-redirect-creation-module.md) |
| ~~PP-T3~~ | **Obsolète** → remplacée par [feature 37](./37-traduction-module-par-copie.md) | Tutoriel | back+front | — | [fiche](./PP-T3-traduction-mini-cours.md) |
| PP-T4 | Bibliothèque de blocs sticky (régression de 15) | Tutoriel | front | moyenne | [fiche](./PP-T4-bibliotheque-blocs-sticky.md) |
| PP-M1 | Loading à l'envoi d'images en MP | Messagerie | front | basse | [fiche](./PP-M1-messagerie-loading-upload.md) |
| PP-P1 | PDP manquante (tutoriels + profil public) | Photo de profil | front (+back léger) | haute | [fiche](./PP-P1-photo-profil-manquante.md) |
| PP-S1 | Profil privé : message clair | Interactions | front (+back statut) | moyenne | [fiche](./PP-S1-profil-prive-message.md) |
| PP-S2 | Pseudos cliquables (cards questions + tutoriel) | Interactions | front | moyenne | [fiche](./PP-S2-pseudos-cliquables.md) |

**Rappel** : un fix n'est « fait » que s'il est propre, ergonomique, sans émoji, traduit, accessible et responsive.
