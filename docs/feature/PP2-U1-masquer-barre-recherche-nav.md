# PP2-U1 · Masquer la barre de recherche globale (nav)

> Lot FIX-PREPROD-2 · Domaine : UI / Navigation · Type : front · Priorité : moyenne

## Objectif

Retirer **l'affichage** de la barre de recherche globale présente dans la barre de navigation (desktop **et** tiroir mobile), tout en **conservant le code et l'endpoint** de recherche (réactivables plus tard).

## Décision (cf. arbitrage PO)

- Cible : **uniquement la recherche globale de la nav** (pas le forum, pas la page Découverte).
- Portée : **masquer la barre seulement**, ne pas supprimer la fonctionnalité ni la route de recherche.

## Zones de code

- `front/src/app/components/misc/nav-bar/nav-bar.component.html`
  - bloc desktop : `li.nav-search-item` / `form.nav-search` (~lignes 46-61)
  - bloc tiroir mobile : `form.drawer-search` (~lignes 240-254)
- `nav-bar.component.ts` (la méthode `submitSearch` peut rester en place, inutilisée)

## Étapes d'implémentation (front)

1. Retirer (ou désactiver via un drapeau) les deux formulaires de recherche de la nav (desktop + drawer). Préférer un **retrait propre du markup** plutôt qu'un `display:none`.
2. Conserver `submitSearch`, les clés i18n (`nav.searchPlaceholder`, `nav.searchLabel`) et la route/page de recherche (non supprimées) pour réactivation future.
3. Vérifier que le **layout de la nav reste équilibré** sans la barre (cf. [PP-R1](./PP-R1-navbar-responsive.md)) — pas de trou ni de désalignement, desktop et mobile.
4. Nettoyer le CSS devenu inutile **uniquement** s'il n'est pas réutilisé ailleurs.

## Points d'attention

- Ne pas casser la navigation/raccourcis clavier de la nav.
- Garder la page/route de recherche accessible (juste plus de barre dans la nav).

## Critères d'acceptation

- Plus aucune barre de recherche dans la nav (desktop et tiroir mobile).
- Le code et l'endpoint de recherche restent en place (réactivables).
- Layout de la nav propre et équilibré, clair et sombre.
