# PP-S1 · Interactions — profil privé : message clair (≠ inexistant)

> Lot FIX-PREPROD · Domaine : Interactions sociales · Type : front (+back statut) · Priorité : moyenne · Dépend de : — · Recoupe : [PP-S2](./PP-S2-pseudos-cliquables.md), [33 Modération & rôles](./33-systeme-moderation-roles.md)

## Objectif

Quand un utilisateur clique sur un pseudo menant à un **profil privé**, afficher un message explicite « profil privé » au lieu de laisser entendre que le compte est « possiblement inexistant ».

## Symptôme / cause

`components/user/public-profile/public-profile.component.ts` ne gère qu'un état `notFound` (template : `@else if (notFound() || !profile())` → `profile.publicProfile.notFoundTitle`). Les cas **« privé »** (accès refusé) et **« introuvable »** (slug inexistant) sont **confondus**.

## Zones de code

- `front/src/app/components/user/public-profile/public-profile.component.ts` + `.html`
- *Back* : endpoint de profil public — doit distinguer **403** (privé) de **404** (introuvable)

## Étapes d'implémentation

### Back (vérification/ajustement)
1. Vérifier le code renvoyé par l'endpoint profil public : un profil existant mais privé doit renvoyer **403** (`ProblemDetails`), un slug inexistant **404**. Ajuster si l'API renvoie 404 dans les deux cas.

### Front
2. Ajouter un état distinct `isPrivate` (signal) alimenté quand l'API répond **403**.
3. Template : trois branches — chargement, **profil privé** (`profile.publicProfile.privateTitle` + texte), **introuvable** (`notFoundTitle` existant).
4. Nouvelles clés i18n (`privateTitle`, `privateBody`) dans tous les fichiers de langue.
5. Illustration cohérente (`EmptyState` / mascotte, [24](./24-design-system-composants-partages.md)) ; **pas d'émoji**.

## Points d'attention

- Ne pas divulguer d'info sensible sur un profil privé (juste « privé », pas de détails du compte).
- Cohérence avec la logique de confidentialité existante (visibilité du profil).

## Critères d'acceptation

- Un profil privé affiche « Ce profil est privé » sans ambiguïté.
- Un slug inexistant garde « profil introuvable ».
- Les deux cas s'appuient sur 403 vs 404 renvoyés par l'API.
