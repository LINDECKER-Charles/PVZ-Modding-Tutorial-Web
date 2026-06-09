# 30 · Refonte Messagerie — design + complétion

> Phase 1 — Feature (refonte design) · Dépend de : [24 Design-system](./24-design-system-composants-partages.md) · Lié à : [03 Messagerie](./03-messagerie.md), [16 Photos en MP](./16-photos-messages-prives.md) · Réf. design : `design/pages/messages.jsx`, `design/Messages.html`

## Objectif

Appliquer le design à la **messagerie** (`/messages`, `MessagingComponent`) et combler les écarts, **sans régresser** les acquis (composer gelé, accusés de lecture, « charger plus ancien », temps réel SignalR, i18n).

## À implémenter (présent dans le DESIGN, manquant dans le code)

- **Recherche de conversations** (`conv-search` + clear ✕ + état « aucun résultat »).
- **Compteur total de non-lus** dans l'en-tête de la colonne liste (le badge par conversation existe déjà).
- **Indicateur de présence en ligne** (pastille + « ● Online now » / « Last seen X ») → *implication backend* : statut online via SignalR + `lastSeenAt`.
- **`RoleTag`** à côté du nom (liste + en-tête du fil) → *backend* : `role` sur `ConversationUser`.
- **Pièces jointes / images dans le composer** (bouton joindre, `attach-chip` supprimables, bulles image) → **= feature 16** (le gros chantier backend/upload est porté par la feature 16 ; ici on intègre l'UI design).
- **Séparateur de jour** dans le fil (« Today », « Yesterday »).
- **Bouton info conversation** (ⓘ) — fusionner avec le lien profil existant.
- **Préfixe « Vous : »** sur le dernier message quand l'utilisateur en est l'auteur.
- **Breadcrumb** + **états riches** (composant 24) : skeletons, error+retry, empty illustré (mascotte « Pick a conversation »).
- Format d'heure relatif (« 2m / 1h / Lun ») sur les conversations.

## À préserver (présent dans le code, absent du design)

**Composer gelé** (modération, compte `BANNED`), **accusés de lecture** (`read`/`sent` via `readAt`), **pagination « charger les messages plus anciens »**, **lien profil** de l'interlocuteur, **temps réel SignalR** (`unreadTotal` autoritatif), **i18n**.

## Fichiers impactés

- `front/src/app/components/user/messaging/`, `messaging-bell/`
- `front/src/app/models/user/message.model.ts` (champs `role`, présence)
- Backend : présence/last-seen, `role` sur `ConversationUser`, recherche `q` (+ pièces jointes via feature 16)

## Points d'attention

- **Présence en ligne** = vrai chantier temps réel (SignalR) ; livrable indépendamment du reste de l'UI.
- **Pièces jointes** : ne pas dupliquer la feature 16 — coordonner (UI ici, backend là-bas) ; confidentialité des médias de MP (endpoint protégé, noms GUID).
- **i18n / thèmes / a11y** maintenus.

## Critères d'acceptation

- La messagerie reflète la maquette (recherche, présence, RoleTag, séparateurs de jour, états riches).
- Composer gelé, accusés de lecture, load-older et temps réel restent fonctionnels.
- Les pièces jointes s'intègrent via la feature 16.
