# PP-T2 · Tutoriel — redirection après création d'un module brouillon

> Lot FIX-PREPROD · Domaine : Tutoriel · Type : front · Priorité : basse · Dépend de : — · Recoupe : [FIX-5](./FIX-backlog.md), [28 Détail module](./28-page-detail-module.md)

## Objectif

Après création d'un module en brouillon, rediriger vers la **page détail du module** plutôt que vers le hub.

## Symptôme / cause

Aujourd'hui, après création d'un brouillon, l'utilisateur est renvoyé vers `/<lang>/tutorial`. Attendu : `/<lang>/tutorial/module/<slug-du-module>`.

## Zones de code

- `front/src/app/components/tutorial/module-editor/` (logique de création / navigation post-submit)
- Route existante `tutorial/module/:slug` → `ModuleDetailComponent` (déjà en place, cf. FIX-5)

## Étapes d'implémentation (front)

1. À la réponse de création (le back renvoie le module créé, dont le **slug**), naviguer vers `['/tutorial/module', slug]` via le pipe `locLink` (préfixe langue).
2. Utiliser le slug **réel renvoyé par l'API** (slug auto-généré avec suffixe), jamais une valeur reconstruite côté front.
3. Conserver un feedback de succès (toaster) cohérent avec le reste de l'éditeur.
4. Gérer l'échec : rester sur l'éditeur avec erreur inline (pas de redirection en cas d'échec).

## Points d'attention

- S'assurer que la réponse de création expose bien le slug ; sinon, l'ajouter au DTO de retour côté back (léger).
- Cohérent avec [PP-P1](./PP-P1-photo-profil-manquante.md) (la page détail doit afficher correctement l'auteur).

## Critères d'acceptation

- Créer un brouillon de module mène directement à `/<lang>/tutorial/module/<slug>`.
- En cas d'échec, pas de redirection ; erreur inline affichée.
