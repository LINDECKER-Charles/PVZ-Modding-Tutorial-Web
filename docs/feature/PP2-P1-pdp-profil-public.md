# PP2-P1 · Photo de profil absente sur le profil public (re-fix)

> Lot FIX-PREPROD-2 · Domaine : Photo de profil · Type : front (+back léger) · Priorité : haute · Suite de : [PP-P1](./PP-P1-photo-profil-manquante.md) (non corrigé sur ce point) · Recoupe : [18 Avatars](./18-avatars-formats-alternatifs.md)

## Objectif

Afficher la vraie PDP sur le **profil public utilisateur**, où l'on voit encore l'**initiale** (première lettre) au lieu de la photo. La partie « tutoriels » de PP-P1 est corrigée ; **le profil public ne l'est pas**.

## Symptôme / cause probable

`app-avatar` bascule sur l'initiale si le `slug` est absent **ou** si l'`<img>` échoue. Sur le profil public, soit le composant ne reçoit pas le `slug`, soit le profil public utilise un markup maison affichant l'initiale, soit l'URL d'avatar échoue pour ce contexte.

## Zones de code

- `front/src/app/components/user/public-profile/` (template + TS)
- `front/src/app/components/shared/avatar/avatar.component.ts`
- `front/src/app/services/utils/avatar-url.ts` (`avatarUrlForSlug`)
- DTO profil public côté back (présence du `slug`)

## Étapes d'implémentation

1. **Inspecter** la page profil public : l'avatar passe-t-il par `app-avatar` avec `[slug]` ? L'`<img>` résout-elle en 200 ?
2. Si markup ad hoc → remplacer par `app-avatar [slug] [username] [size]` (et `[srcset]` pour les variantes WebP).
3. Vérifier que le **DTO du profil public** expose bien le `slug` nécessaire ; sinon l'ajouter côté back.
4. Vérifier `avatarUrlForSlug` dans ce contexte (base d'URL, encodage) et le service statique des avatars.
5. L'initiale ne doit rester que pour un compte **réellement sans** PDP.

## Critères d'acceptation

- La vraie PDP s'affiche sur le profil public d'un utilisateur qui en a une.
- L'initiale n'apparaît que pour les comptes sans photo.
- Cohérent avec l'affichage déjà corrigé côté tutoriels (PP-P1).
