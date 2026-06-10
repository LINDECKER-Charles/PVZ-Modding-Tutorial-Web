# PP-M1 · Messagerie — indicateur de chargement à l'envoi d'images

> Lot FIX-PREPROD · Domaine : Messagerie · Type : front · Priorité : basse · Dépend de : — · Recoupe : [16 Photos en MP](./16-photos-messages-prives.md), [30 Refonte messagerie](./30-refonte-messagerie.md)

## Objectif

Afficher un état de chargement pendant l'upload d'une image en message privé (aucun retour visuel aujourd'hui).

## Zones de code

- `front/src/app/components/user/messaging/`
- `front/src/app/services/user/messaging-store.service.ts`

## Étapes d'implémentation (front)

1. À la sélection/envoi d'une image, insérer immédiatement une **bulle optimiste** en état « envoi en cours » (placeholder + spinner / barre de progression si disponible).
2. Suivre l'état d'upload (en cours / réussi / échoué) dans le store ; remplacer le placeholder par l'image réelle à la confirmation.
3. **Échec** : marquer la bulle en erreur avec message clair + action **Réessayer** ; ne jamais laisser un envoi silencieusement perdu.
4. Désactiver le double envoi pendant l'upload ; conserver la saisie de texte utilisable.
5. **a11y** : `aria-busy` sur la bulle en cours ; **pas d'émoji** (SVG `currentColor`).

## Points d'attention

- Réutiliser le pattern d'upload existant (cf. feature 16) ; si l'API ne renvoie pas de progression, un spinner indéterminé suffit.
- Gérer les images lourdes (feedback dès le début de l'upload, pas seulement à la fin).

## Critères d'acceptation

- L'utilisateur voit clairement qu'une image est en cours d'envoi.
- Succès et échec donnent un feedback explicite ; réessai possible en cas d'échec.
- Aucun envoi silencieux ni double envoi.
