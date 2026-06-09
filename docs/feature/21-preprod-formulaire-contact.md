# 21 · Formulaire de contact (footer + admin + email)

> Phase 2 — Pré-prod · Dépend de : [07 Mentions légales](./07-preprod-mentions-legales.md) (footer) · Débloque : —

## Objectif

Ajouter un **formulaire de contact** dans le footer pour **signaler un problème** ou **faire un retour (feedback)**. Les demandes sont **consultables dans le panneau admin** et **envoyées par email aux administrateurs**.

## État existant

- Service email déjà présent (`Infrastructure/Services/Security/Email`, `EmailNormalizer`) → réutiliser pour la notification aux admins.
- Footer mis en place avec la feature 07 (mentions légales).
- Panneau admin existant.

## Dépendances

- **Amont** : feature 07 (footer) ; service email existant.
- **Aval** : aucune. Alimente l'audit/admin.

## Étapes principales

### Backend
1. Entité `ContactRequest` (`Type` = problème|feedback, `Email`, `Subject`, `Message`, `UserId?` si connecté, `Status` = nouveau|traité, `CreatedAt`). Migration.
2. `POST /api/contact` (public, `RateLimit` strict + anti-spam) :
   - valide et persiste la demande,
   - envoie un email aux administrateurs (liste configurable),
   - renvoie une confirmation.
3. Admin : `GET /api/admin/contact` (liste paginée + filtre par type/statut), `POST /api/admin/contact/{id}/status` (marquer traité).
4. Optionnel : honeypot / captcha léger pour limiter le spam.

### Frontend
1. Lien « Contact / Signaler un problème » dans le footer → page ou modale avec formulaire (type, email, sujet, message).
2. Validation + message de confirmation ; textes via clés i18n (feature 10).
3. Panneau admin « Demandes de contact » : liste, détail, marquage traité.

## Fichiers impactés

- `back/Domain/Entities/` (`ContactRequest`) + `Migrations/`
- `back/API Layer/Controllers/` (public `ContactController` + `Admin/`)
- `back/Infrastructure/Services/` (réutilise le service email)
- `front/src/app/components/misc/` (formulaire) + `.../admin/` (liste)
- Footer partagé + fichiers i18n

## Points d'attention

- **Anti-spam** : `RateLimit`, honeypot, validation d'email ; ne pas exposer d'endpoint d'envoi de mail ouvert à l'abus.
- **Email admins** : liste d'adresses configurable (appsettings/secret), pas en dur.
- **RGPD** : un email/message = donnée personnelle → cohérent avec la politique de confidentialité (feature 07).
- **i18n** : formulaire et emails traduisibles.
- **Fiabilité** : si l'envoi d'email échoue, la demande doit quand même être persistée (l'admin la voit dans le panneau).

## Critères d'acceptation

- Un visiteur envoie un signalement/feedback depuis le footer.
- La demande est persistée, visible dans l'admin, et un email part vers les administrateurs.
- L'endpoint public est protégé contre le spam.
- Aucun texte en dur (clés i18n).
