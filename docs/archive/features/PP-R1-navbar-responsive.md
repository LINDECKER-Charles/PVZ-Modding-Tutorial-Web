# PP-R1 · Barre de navigation responsive + revue du layout

> Lot FIX-PREPROD · Domaine : Responsive · Type : front · Priorité : haute · Dépend de : — · Recoupe : [22 Vérif responsive](./22-test-responsive.md), [32 Style global](./32-style-global-charte.md)

## Objectif

Rendre la barre de navigation **robuste à toutes les largeurs d'écran** (aucun débordement, chevauchement ni scroll horizontal), en multipliant les points de rupture utiles. À force d'ajouts, certaines largeurs intermédiaires cassent : on reprend le layout de fond.

## Symptôme / cause

- La nav ne s'adapte pas correctement ; des éléments débordent ou se chevauchent à certaines tailles (notamment les paliers **entre** breakpoints standards).
- Cause probable : largeurs fixes / `flex` sans `min-width: 0`, absence de repli progressif quand le nombre d'items dépasse l'espace, breakpoints trop espacés.

## Zones de code

- `front/src/app/components/misc/nav-bar/` (composant + CSS)
- `front/src/app/components/misc/nav-menu/`
- Styles globaux de layout / conteneur (`styles.css` ou équivalent, variables de largeur max)

## Étapes d'implémentation (front)

1. **Audit largeurs** : tester en continu de ~320 px à ≥1920 px (pas seulement 640/768/1024/1280). Lister les largeurs qui cassent.
2. **Refonte du conteneur nav** :
   - Passer la barre en `flex` avec `min-width: 0` sur les enfants élastiques pour autoriser la troncature/repli.
   - Zones logiques : marque (gauche), liens (centre), actions utilisateur (langue, profil, cloches) (droite). Chaque zone se réduit/replie indépendamment.
3. **Repli progressif** :
   - Définir des breakpoints multiples (ex. `sm/md/lg/xl` + paliers intermédiaires custom) qui, au fur et à mesure que l'espace manque : (a) réduisent les libellés en icônes, (b) regroupent les liens secondaires dans un menu « plus », (c) basculent en menu burger (`nav-menu`) en dessous d'un seuil.
   - Le burger existe déjà côté admin ; réutiliser un pattern cohérent ici.
4. **Texte & i18n** : prévoir que les libellés traduits sont **plus longs** dans certaines langues (de/fr) → tester avec les langues les plus verbeuses ; ne pas dimensionner sur le français seul.
5. **a11y** : menu replié ouvrable au clavier, `aria-expanded`, focus piégé dans le panneau ouvert, `aria-label` sur le bouton burger.
6. **Sans émoji** : icônes en SVG `currentColor` ou sprites PvZ.

## Points d'attention

- **SSR** : pas de calcul de largeur côté serveur ; le repli doit être purement CSS (media queries / container queries) pour éviter un flash au rendu.
- Envisager des **container queries** si le repli dépend de l'espace réel disponible plutôt que du viewport.
- Vérifier l'interaction avec une éventuelle barre collante (`sticky`) et le z-index des cloches/menus.

## Critères d'acceptation

- Aucune casse d'affichage de la nav (overflow, chevauchement, scroll horizontal) sur **tout** le spectre de largeurs testé.
- Repli progressif cohérent et burger fonctionnel en petit écran.
- Navigation entièrement utilisable au clavier ; focus visible.
- Rendu correct dans les langues les plus verbeuses, en thèmes clair et sombre.
