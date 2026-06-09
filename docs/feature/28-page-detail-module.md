# 28 · Page Détail d'un module (NOUVELLE PAGE)

> Phase 1 — Feature (refonte design) · Dépend de : [24 Design-system](./24-design-system-composants-partages.md), [27 Hub tutoriel](./27-refonte-hub-tutoriel.md) (logique de gating à factoriser) · Réf. design : `design/app/module.jsx`

## Objectif

**Créer une page de détail de module** (aperçu lecture seule d'un module et de ses mini-cours). Cette page **n'existe pas** dans le code actuel : ni route, ni composant. Le design l'introduit et le hub y mène déjà conceptuellement.

## Constat (analyse design↔code)

- **Aucune route** `tutorial/module/:slug` en lecture (seules `module/new`, `module/:slug/edit` existent, réservées MODDER).
- **Aucun composant** `module-detail/`.
- **MAIS le backend est prêt** : `ModuleService.getBySlug()` renvoie déjà un `ModuleDetail` complet (`author`, `summary`, `status`, `translations`, `createdAt/updatedAt`, `lessons[]` avec `summary`/`readingMinutes`/`difficulty`/`status`). **Aucun nouvel endpoint nécessaire.**

## À implémenter (toute la page)

- **Route publique** `tutorial/module/:slug` (à déclarer **après** `module/new` pour éviter la collision ; `module/:slug/edit` reste plus spécifique). Utiliser `getBySlug` + `LocLinkPipe`.
- **Composant `ModuleDetailComponent`** (`components/tutorial/module-detail/`).
- Blocs design : **en-tête `PageHead`** (breadcrumb « Tutorial › Module N », kicker, titre, lead=summary) ; **emblème module** (numéro + `SunRating`) ; **sidebar TOC** « In this module » (leçons du module seul, états done/locked/current) ; **sidebar « Available in »** (chips de traductions) ; **carte de progression du module** (% + « X of Y fused » + `ProgBar` + badge or si complété) ; **carte Resume/Start locale au module** ; **barre modérateur** (Add mini-course / Edit, MODDER+) ; **bandeau méta** (auteur+avatar, nb mini-cours, durée totale, difficulté max, « Updated ») ; **liste détaillée des mini-cours** (index, état, titre, **résumé**, `SunRating` + minutes, badge Fused, CTA Continue/Review/Start) ; **pont forum** (« Questions about this module? » + bouton).

## À réutiliser / factoriser (du curriculum)

La **logique de gating/séquence** (`unlockedIds`, reprise) et `ProgressService` du `CurriculumComponent` (feature 27) — idéalement **extraite dans un service/util partagé** pour ne pas la dupliquer. `TranslationSwitcher`, `LocLinkPipe`, i18n.

## Calculs front (pas de backend)

`% module`, **difficulté agrégée** = `max(difficulty)`, **minutes totales** = `Σ readingMinutes`, premier mini-cours à reprendre, états de verrouillage (via progression).

## Fichiers impactés

- `front/src/app/app.routes.ts` (nouvelle route)
- `front/src/app/components/tutorial/module-detail/` (nouveau)
- `front/src/app/services/request/tutorial/module.service.ts` (`getBySlug`, existant)
- Factorisation de la logique de séquence depuis `curriculum/`
- Fichiers i18n (`tutorial.module.*`)

## Points d'attention

- **Routing** : ordre des routes (`new` avant `:slug`) pour éviter la collision.
- **Lecture seule** : pas de drag-drop ici (réservé au curriculum/éditeur).
- **États** : loading (skeleton), empty (module sans mini-cours), error (+ retry) via composants 24.
- **Responsive** : sidebar repliable < 1024px (réutiliser le pattern `toc-toggle` du curriculum).
- **Lien forum par module** : générique `/forum` pour l'instant (un champ `discussionTopicSlug` au niveau module serait un ajout backend optionnel).

## Critères d'acceptation

- La route `tutorial/module/:slug` affiche la page d'aperçu conforme à la maquette.
- Progression, états de leçon (done/locked/current) et reprise reflètent la progression réelle.
- Aucun nouvel endpoint requis ; i18n et `locLink` respectés ; états vide/chargement/erreur gérés.
