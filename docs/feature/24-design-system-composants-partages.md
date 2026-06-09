# 24 · Design-system — composants partagés PvZ (socle de la refonte)

> Phase 1 — Feature (refonte design) · Dépend de : refacto terminé · Débloque : [25](./25-refonte-forum-liste.md), [26](./26-refonte-detail-question.md), [27](./27-refonte-hub-tutoriel.md), [28](./28-page-detail-module.md), [29](./29-refonte-editeur-lecon.md), [30](./30-refonte-messagerie.md), [31](./31-refonte-notifications.md)

## Objectif

Créer **une fois** les composants/primitives de design réutilisés par toutes les pages refondues d'après les maquettes Claude Design (`design/`). Évite de réimplémenter le même chrome 7 fois et garantit la cohérence visuelle (charte « parchemin / bois / soleil » PvZ).

## Contexte (issu de l'analyse design↔code)

Les maquettes (`design/pages/shared.jsx`, `design/app/components.jsx`) factorisent un ensemble de primitives présentes sur quasiment toutes les pages : en-tête hero, états vide/erreur/chargement illustrés (mascottes), badge de rôle, pagination numérotée, contrôles de difficulté en soleils. Le code Angular ne les a pas encore en composants partagés.

## Composants à créer (dans `components/shared/`)

1. **`PageHead`** (hero) : bandeau avec ciel + `ph-sun` (soleil décoratif), **kicker** (ex. « 🌱 Learning path », « 🪧 Community », « ✎ MODDER studio »), titre, lead, slot d'actions à droite. Remplace les `<h1>` plats.
2. **`EmptyState`** : illustration mascotte (`mascotte-idle` / `mascotte-thinking`), titre, paragraphe, slot CTA. Doit gérer le **double cas** : « vide global » vs « vide pour ce filtre ».
3. **`ErrorState`** : mascotte (`goodzombies`), message + bouton **Réessayer** (retry).
4. **`SkeletonLines` / `SkeletonCard`** : squelettes animés (lignes, cartes, cercles d'avatar) pour le chargement.
5. **`RoleTag`** : badge de rôle (modder / admin / super-admin) affiché à côté d'un nom (messagerie, notifications, commentaires).
6. **`Pagination`** (numérotée) : pages `1 … 4 5 6 … N` avec ellipses + flèches ‹ ›, et ligne « Affichage X–Y sur N ». Remplace les paginations prev/next.
7. **`SunRating`** (lecture) : affiche une difficulté 1–3 en soleils (`sun.png`, états off). À factoriser depuis le curriculum existant.
8. **`SunPicker`** (édition) : sélecteur de difficulté à soleils cliquables (réutilise le champ `difficulty` existant).
9. **`ProgBar`** : barre de progression (à factoriser depuis `prog-bar` du curriculum).
10. **`FusionSep`** : séparateur décoratif PvZ.

## Dépendances

- **Amont** : refacto terminé.
- **Aval** : toutes les fiches de refonte 25→31 consomment ces composants.

## Fichiers impactés

- `front/src/app/components/shared/` (nouveaux composants standalone + specs)
- `front/src/app/assets/pvzf/` ou `back/wwwroot/public/` (vérifier la présence des sprites : `mascotte-*`, `sun`, `gold-badge`, `golden-bean`, `panneau`, `paper`, `bubble`, `silver-lock`, `book`, `glove`, `warning`, `goodzombies`)
- Fichiers i18n (clés génériques : `common.retry`, `common.empty`, `common.showingRange`…)

## Points d'attention

- **i18n** : tous les libellés via clés ngx-translate (les maquettes sont en anglais en dur). Aucun texte figé.
- **a11y** : `EmptyState`/`ErrorState` avec rôles ARIA, bouton retry focusable ; `Pagination` navigable au clavier ; `SunPicker` utilisable au clavier (radiogroup).
- **Thèmes** : respecter les tokens clair/sombre (recoupe la feature 23).
- **Assets** : confirmer que tous les sprites référencés par le design existent côté Angular ; sinon importer depuis `design/assets/`.
- **Pas de sur-ingénierie** : composants simples, sans état métier, pilotés par `@Input`.

## Critères d'acceptation

- Les 10 primitives existent comme composants standalone réutilisables, testés.
- Elles sont entièrement traduites (aucun texte en dur) et compatibles thèmes clair/sombre.
- Une page de démo (ou les specs) montre chaque composant dans ses états.
