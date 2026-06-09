# 29 · Refonte Éditeur de leçon (ajout tuto) — design + complétion

> Phase 1 — Feature (refonte design) · Dépend de : [24 Design-system](./24-design-system-composants-partages.md) · Réf. design : `design/app/lesson-editor.jsx` · Lié à : [15 Palette sticky](./15-editeur-menu-blocs-sticky.md)

## Objectif

Appliquer le design à l'**éditeur de leçon** (`/tutorial/.../lecon/new` et `/lecon/:slug/edit`, `LessonEditorComponent`). Le code est déjà plus avancé que la maquette : les écarts sont surtout **du chrome** + quelques contrôles visuels. Ne rien régresser.

## À implémenter (présent dans le DESIGN, manquant dans le code)

- **En-tête hero `page-head`** : kicker « ✎ MODDER studio », **titre live** (« Editing: {titre} » / « New mini-course »), breadcrumb stylé.
- **Badge de statut permanent** (● Published / ○ Draft) en haut à droite (en plus du `<select>`).
- **`SunPicker`** (difficulté en soleils cliquables, composant 24) en remplacement/complément du `<select>` difficulté — réutilise le champ `difficulty` (pas de migration).
- **Barre d'actions sticky** : segmented Draft/Published + bouton **« Live preview »** (ouvre la leçon réelle) + Save draft + Publish. *(Recoupe la feature 15 pour le côté sticky de la palette.)*
- **Drop-zone « tail »** explicite (« ＋ Drop a block here ») en fin de canvas pour la découvrabilité.
- **État « Empty canvas » mascotté** (composant 24) au lieu d'un texte simple.
- **Écran de gating MODDER stylé** (« Reserved for modders », `silver-lock`) si le composant est atteint sans le rôle (sinon confirmer que le guard de route suffit).

## À préserver (présent dans le code, absent du design)

**Blocs `image` / `gallery` / `compare`** avec upload (Sharp/srcset), **historique de versions** (+ restauration), **liaison de traductions multilingues** (`linkTranslation`, langues manquantes, `TranslationSwitcher`), **validation par bloc** (maxlength, URL vidéo parsée, anti-bloc vide), **a11y** (`aria-live`, monter/descendre clavier, `cdkDragHandle`), **repli des blocs** + libellés, **drawer palette responsive** + scrim, **suppression admin**, statut `archived`, toaster/i18n.

## Fichiers impactés

- `front/src/app/components/tutorial/lesson-editor/`
- Composants partagés (feature 24, dont `SunPicker`)

## Points d'attention

- **Aucune implication backend** : blocs typés, callouts (allowlist), difficulté 1–3, statut, traductions, versions déjà gérés.
- **Cohérence avec la feature 15** (palette sticky) : mutualiser la barre sticky.
- **Ne pas réduire** l'éditeur aux 4 types de blocs du design : conserver image/gallery/compare.
- **i18n / thèmes / a11y** maintenus.

## Critères d'acceptation

- L'éditeur reflète la charte (hero, titre live, badge statut, SunPicker, barre sticky, drop-zone, empty mascotté).
- Tous les types de blocs, l'historique, le multilingue et la validation restent fonctionnels.
