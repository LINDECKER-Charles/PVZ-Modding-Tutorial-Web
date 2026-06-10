# PP-G1 · Gestion des langues (interface ≠ filtrage) + persistance des filtres

> Lot FIX-PREPROD · Domaine : Global · Type : front (+back léger) · Priorité : haute · Dépend de : — · Recoupe : [06 Multilingue](./06-tutoriels-multilingues.md), [10 Check i18n](./10-preprod-check-i18n.md), diagnostic i18n (`admin/dev-test/lang-detection-test`)

## Objectif

Découpler la **langue d'interface** (celle de la nav) de la **langue de filtrage du contenu**, et **persister tous les filtres/réglages** utilisateur en `localStorage`. Aujourd'hui la langue d'interface est corrélée à tort à d'autres systèmes (dont le filtrage).

## Comportement cible

1. **Première connexion** : détecter la langue de l'utilisateur (claim JWT `lang` si connecté, sinon `navigator.languages` / `Accept-Language`), puis **l'enregistrer côté client**.
2. **Changement de langue** (sélecteur de la nav) : réenregistrer la valeur. Cette langue pilote **uniquement l'interface** (i18n des libellés). Elle ne pilote plus aucun filtre.
3. **Filtrage de contenu** : valeur **par défaut = langue détectée à la première connexion**, figée ensuite ; changer l'interface **ne modifie plus** le filtre. L'utilisateur peut changer le filtre indépendamment.
4. **Tous les filtres et réglages** (langue de filtrage, tri, statut, recherche persistante, pagination par page, densité…) sont **persistés en `localStorage`** et restaurés au chargement.

## Zones de code

- `front/src/app/services/core/language.ts` (service langue)
- `front/src/app/components/misc/language-switcher/`
- `front/src/app/services/request/i18n/i18n.service.ts`
- Tous les composants à filtres : `components/forum/topic-list/`, `components/tutorial/curriculum/`, etc.

## Étapes d'implémentation (front)

1. **Clarifier deux notions distinctes** dans le service de langue :
   - `interfaceLang` (signal) ← persistée sous `localStorage['pvzf.lang.interface']`.
   - `detectedLang` (calculée une seule fois à la première visite) ← persistée sous `localStorage['pvzf.lang.detected']`.
2. **Détection initiale** : si `pvzf.lang.detected` absent, calculer depuis JWT/`navigator.languages`, écrire `detected` ET initialiser `interface` avec la même valeur.
3. **Sélecteur de nav** : `setInterfaceLang(code)` met à jour le signal + `localStorage`, applique la traduction ngx-translate. **Ne touche pas** aux filtres.
4. **Service de préférences de filtres** (nouveau ou centralisé) :
   - Clé namespacée par écran, ex. `localStorage['pvzf.filters.forum'] = { lang, sort, status, perPage, q? }`.
   - `getFilters(scope, defaults)` / `setFilters(scope, partial)`. Défaut de `lang` = `detectedLang`.
   - Les composants lisent/écrivent via ce service au lieu d'un état volatile.
5. **Migration douce** : si d'anciennes préférences corrélées existent, les ignorer/réinitialiser proprement (pas de crash si JSON invalide).

## Structure localStorage proposée

```jsonc
"pvzf.lang.interface": "fr"            // langue de l'UI (nav)
"pvzf.lang.detected":  "fr"           // langue détectée à la 1re connexion (défaut des filtres)
"pvzf.filters.forum":  { "lang": "fr", "sort": "recent", "status": "questions", "perPage": 20 }
"pvzf.filters.tutorial": { "lang": "fr", "perPage": 12 }
// … une clé par écran filtrable
```

## Points d'attention

- **SSR** : `localStorage` indisponible au rendu serveur → encapsuler tout accès dans une garde plateforme (`isPlatformBrowser`) et hydrater côté client ; éviter le flash de mauvaise langue.
- **Utilisateur connecté** : la langue d'interface peut rester synchronisée avec le claim JWT `lang` à la connexion, mais le choix explicite client **prime** ensuite (cohérent avec le diagnostic i18n existant).
- **Cohérence** : un seul point d'entrée pour écrire la langue d'interface (éviter les écritures dispersées qui ont causé la corrélation).
- **i18n** : aucun texte en dur ; le sélecteur reste traduit.

## Critères d'acceptation

- Changer la langue d'interface n'altère **aucun** filtre.
- Le filtre de langue démarre sur la langue détectée à la première connexion puis reste indépendant.
- Tous les filtres survivent à un rechargement (restaurés depuis `localStorage`).
- Aucun crash SSR ; pas de flash de langue incorrecte.
