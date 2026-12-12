# PP-P1 · Photo de profil manquante (tutoriels + profil public)

> Lot FIX-PREPROD · Domaine : Photo de profil · Type : front (+back léger) · Priorité : haute · Dépend de : — · Recoupe : [18 Avatars formats alternatifs](./18-avatars-formats-alternatifs.md), [FIX-1](./FIX-backlog.md)

## Objectif

Afficher la vraie photo de profil (PDP) là où elle manque : **image cassée dans les tutoriels** et **initiale au lieu de la PDP sur le profil public**.

## État existant (analyse)

Le composant partagé `app-avatar` (`components/shared/avatar/avatar.component.ts`) :
- résout l'image **par `slug`** via `avatarUrlForSlug` (+ `srcset` WebP, feature 18) ;
- bascule sur le **fallback initiale** si `slug` absent **ou** si l'`<img>` échoue (404 = pas de photo).

→ Si la PDP ne s'affiche pas, c'est soit que le **slug n'est pas transmis** au composant à ces endroits, soit que l'**URL d'avatar échoue** (résolution ou service statique).

## Zones de code

- `front/src/app/components/shared/avatar/avatar.component.ts`
- `front/src/app/services/utils/avatar-url.ts` (`avatarUrlForSlug` / `avatarSrcsetForSlug`)
- `front/src/app/components/user/public-profile/`
- Affichage auteur côté tutoriel : `components/tutorial/lesson-detail/`, `components/tutorial/module-detail/`
- Service statique des avatars côté back (cf. [FIX-1](./FIX-backlog.md) : service des `/uploads/...`)

## Étapes d'implémentation

1. **Diagnostic** : ouvrir un tutoriel et un profil public, inspecter l'`<img>` d'avatar → l'URL est-elle correcte (200) ? le `slug` est-il passé ?
2. **Profil public** : s'assurer qu'il utilise `app-avatar` avec `[slug]` et `[username]` (et non un markup maison forçant l'initiale). Si markup ad hoc → le remplacer par `app-avatar`.
3. **Tutoriels** : passer `[slug]` de l'auteur au composant `app-avatar` dans `lesson-detail` / `module-detail` (le DTO auteur expose-t-il le slug ? sinon l'ajouter côté back, léger).
4. **Résolution d'URL** : vérifier `avatarUrlForSlug` (base, encodage du slug) et que le back sert bien le blob (200 pour un compte avec PDP). Recouper FIX-1 (service des `/uploads`).
5. Le fallback initiale ne doit subsister **que** pour les comptes réellement sans photo.

## Points d'attention

- Vérifier que le **DTO auteur** des endpoints tutoriel/profil contient le `slug` nécessaire à la résolution.
- Ne pas régresser le `srcset`/WebP (feature 18).
- Tester comptes **avec** et **sans** PDP (les deux chemins).

## Critères d'acceptation

- La vraie PDP s'affiche dans les tutoriels (plus d'image cassée) et sur le profil public.
- L'initiale n'apparaît que pour les comptes sans photo.
- `srcset`/WebP toujours fonctionnel.
