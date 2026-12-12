# 26 · Refonte Détail d'une question — design + complétion

> Phase 1 — Feature (refonte design) · Dépend de : [24 Design-system](24-design-system-composants-partages.md) · Réf. design : `design/pages/topic-page.jsx`, `design/Topic.html`

## Objectif

Appliquer le design à la **page détail d'une question** (`/forum/:slug`, `TopicDetailComponent` + `comment-thread` + `reaction-bar`) et combler les écarts, **sans régresser** le riche existant (vote ±1, soft-delete, masquage avec motif, snippets, édition inline, acceptation de réponse).

## À implémenter (présent dans le DESIGN, manquant dans le code)

- **Layout 2 colonnes** : rail d'upvote **vertical** à gauche + puce de vues, contenu à droite (au lieu du vote inline dans le title-row).
- **Breadcrumb** « Forum › Catégorie » + méta header enrichie (`U+1F4C2 catégorie · U+1F441 vues · U+1F4AC réponses`).
- **Action « U+1F516 Save » (bookmark)** → *implication backend* : endpoint toggle favori + `isSaved` sur `TopicDetail`.
- **Action « ⚑ Report » (signalement)** pour non-modérateurs → *backend* : endpoint de signalement (alimente la modération, lien feature 05).
- **Tri des commentaires** (Top / Newest) → *backend* : paramètre `sort` sur `commentService.listForTopic`.
- **Bloc « React to this post »** : 6 réactions en grand + libellé.
- **Bandeau « locked » illustré** (cadenas argenté) + **voile « hidden »** stylé ; badge « masqué » dans la rangée de flags du header.
- **Libellé de groupe « Outils de modération »** au-dessus des boutons + invite contextuelle pour anonyme.
- **Composer** : micro-texte bienveillant (« Be kind — every modder started somewhere U+1F331 ») + vignettes des images attachées avant envoi.
- **Hero `PageHead`** (ciel + soleil).

## À préserver (présent dans le code, absent du design)

**Vote up/down ±1** (optimistic + rollback), **soft-delete** des commentaires, **masquage modération avec motif** (modale + `hiddenReason` + badge staff), **édition inline** des commentaires, **réponses 1 niveau + pagination** (« charger plus »), **snippets de code dédiés** (tri par `order`, copier, highlight), **`TranslationSwitcher`**, **publication de brouillon**, **gating fin** (`canManage`/`canModerate`/`isFrozen`), **acceptation de réponse** câblée.

## Fichiers impactés

- `front/src/app/components/forum/topic-detail/` (+ `comment-thread/`, `reaction-bar/`)
- `front/src/app/models/forum/forum.model.ts` (`isSaved`)
- Backend : endpoints bookmark + report ; `sort` sur listing commentaires

## Points d'attention

- **Save/Report = nouveaux endpoints** : peuvent être livrés après le visuel (masquer les boutons tant qu'indisponibles). Report doit alimenter la file de modération (cohérent feature 05).
- **Ne pas remplacer** le vote ±1 par le simple upvote du design : conserver la richesse, juste réorganiser le rail.
- **i18n / thèmes / a11y** : `aria-live` sur copie de snippet, focus géré.

## Critères d'acceptation

- La page reflète la maquette (rail vote, breadcrumb, réactions « big », bandeaux locked/hidden, composer).
- Save, Report et tri des commentaires fonctionnent (dès endpoints disponibles).
- Toutes les fonctions existantes (vote ±1, soft-delete, masquage, snippets, édition, acceptation) restent intactes.
