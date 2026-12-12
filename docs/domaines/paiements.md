[Documentation](../README.md) › Paiements (dons Stripe)

# Paiements (dons Stripe)

*Public : développeurs back/front et opérateurs. Lecture : ~10 min.*

---

Le site n'a pas de vente : il accepte des **dons** (unique, mensuel, annuel) via Stripe Checkout, en euros, avec portail de facturation pour les abonnés. L'API n'enregistre jamais de donnée de carte : tout transite par les pages hébergées de Stripe.

## Sommaire

- [Parcours](#parcours)
- [Endpoints](#endpoints)
- [Règles du Checkout](#règles-du-checkout)
- [Webhook](#webhook)
- [Modèle de données](#modèle-de-données)
- [Configuration](#configuration)
- [Sécurité](#sécurité)
- [Tester en local](#tester-en-local)
- [Limites connues](#limites-connues)
- [Évolutions en cours](#évolutions-en-cours)

## Parcours

```mermaid
sequenceDiagram
    participant U as "Donateur (navigateur)"
    participant F as "Front /:lang/donation"
    participant A as "API .NET"
    participant S as "Stripe"
    U->>F: "choisit type et montant"
    F->>A: "POST /api/donation/checkout {amountCents, type, email?, language}"
    A->>S: "Session Checkout (payment ou subscription)"
    S-->>A: "session.id + url"
    A->>A: "Donation (Pending) enregistrée"
    A-->>F: "{ url }"
    F->>S: "redirection (window.location)"
    U->>S: "paiement sur la page Stripe"
    S-->>U: "redirection /<lang>/donation/success ou /cancel"
    S->>A: "POST /api/donation/webhook (checkout.session.completed)"
    A->>A: "signature, idempotence, Donation = Completed si payée"
    Note over A: "SupporterSince ; lie le client Stripe si l'e-mail correspond"
```

Pages front (`front-pvzf-modding/src/app/routes/payment.routes.ts`, `components/payment/`) :

| Route | Rôle | SEO |
|---|---|---|
| `/:lang/donation` | Choix du type, du montant (présélections de `config/donation.config.ts`) et e-mail si anonyme | `noindex` |
| `/:lang/donation/success` | Retour de paiement | `noindex`, rendu client |
| `/:lang/donation/cancel` | Retour d'abandon | `noindex`, rendu client |
| `/:lang/donation/history` | Historique des dons et bouton portail (authentifié, `authGuard`) | `noindex`, rendu client |

Présélections (euros) : unique 3, 5 (défaut), 10, 20, 50 ; mensuel 2, 5 (défaut), 10, 20 ; annuel 20, 50 (défaut), 100, 200.

Le montant est **validé deux fois** : côté front (100 à 50 000 centimes en dur dans `DonationComponent`) puis côté back (bornes configurables).

## Endpoints

Contrôleur `DonationController` (`back-pvzf-modding/API Layer/Controllers/Payments/`), route `api/donation`. Détail dans la [référence API](../architecture/reference-api.md).

| Méthode et route | Auth | Limite | Rôle |
|---|---|---|---|
| `POST /api/donation/checkout` | Anonyme ou connecté | 10 / heure | Crée la session Checkout, retourne `{ url }` |
| `POST /api/donation/webhook` | Aucune (signature Stripe) | aucune | Reçoit les événements Stripe |
| `GET /api/donation/my-donations?limit=&offset=` | Requise | 60 / min | Dons de l'utilisateur, paginés (max 100, tri par date décroissante) |
| `GET /api/donation/supporter-status` | Requise | 120 / min | `{ isSupporter, since, durationDays }` ; 404 si compte introuvable |
| `POST /api/donation/portal` | Requise | 10 / heure | Crée une session du portail de facturation, retourne `{ url }` |

Le corps du checkout utilise des enums JSON en `snake_case` : `type` vaut `oneshot`, `subscription_monthly` ou `subscription_yearly`. Les statuts exposés sont `pending`, `completed`, `failed`, `refunded`, `cancelled`.

## Règles du Checkout

`StripeService.CreateCheckoutSessionAsync` :

| Règle | Détail |
|---|---|
| Bornes de montant | `Stripe:MinAmountCents` (défaut **100**) à `Stripe:MaxAmountCents` (défaut **50 000**), en centimes ; hors bornes : `400` avec le message `Montant hors limite (...)` |
| Devise | `eur` fixe |
| Mode | `payment` pour `oneshot`, `subscription` pour les deux autres (intervalle `month` ou `year`) |
| Produit | Libellé `Don unique`, `Soutien mensuel` ou `Soutien annuel` (prix créé à la volée via `price_data`) |
| E-mail (connecté) | L'e-mail fourni par le client est **ignoré** : l'adresse du compte est utilisée |
| E-mail (anonyme) | Facultatif. S'il est fourni : format valide (254 caractères max) et **refusé s'il appartient à un compte existant** (`Connectez-vous pour utiliser cette adresse.`). Absent : Stripe Checkout le demande, le webhook le reporte sur la `Donation` |
| Client Stripe | Réutilisé (`Customer`) si le compte a déjà un `StripeCustomerId`, sinon `CustomerEmail` |
| URL de retour | `DonationReturnUrls` : `App:BaseUrl` + langue (`language` de la requête, sinon langue préférée du compte, sinon langue par défaut) : `/<lang>/donation/success?session_id={CHECKOUT_SESSION_ID}` et `/<lang>/donation/cancel` ; le portail revient sur `/<lang>/donation/history` |
| Métadonnées de session | `userId` (vide si anonyme), `type` |
| Persistance | Ligne `Donation` en `Pending` créée à la volée, avec l'identifiant de session ; journal d'audit `DONATION_SESSION_CREATED` |

Les erreurs métier (`ArgumentException`, `InvalidOperationException`) sont traduites en `400` par le `GlobalExceptionHandler` avec leur message ; `UnauthorizedAccessException` en `401` ; `PaymentsUnavailableException` (réglage Stripe absent) en `503` (`Les dons sont momentanément indisponibles.`), le nom du réglage manquant étant journalisé, jamais renvoyé.

## Webhook

`POST /api/donation/webhook`, seule surface d'écriture non authentifiée du site ; durcie en quatre temps :

1. **Charge bornée** : rejet `400` (`Payload trop volumineux.`) si `Content-Length` dépasse **64 KiB** ; la lecture du corps est de plus plafonnée à la borne + 1 même sans longueur fiable (pas de mise en mémoire non bornée).
2. **Signature obligatoire** : en-tête `Stripe-Signature` absent : `400` (`Signature manquante.`). Présent : vérifié par `StripeWebhookVerifier` (`IStripeWebhookVerifier`, HMAC-SHA256 via `EventUtility.ConstructEvent`, fenêtre anti-rejeu de **300 s** mesurée avec `TimeProvider`) ; invalide ou périmé : `UnauthorizedAccessException`, soit `401`. Un `Stripe:WebhookSecret` vide n'est jamais utilisé comme clé HMAC : `503`, que Stripe réessaie. La version d'API n'est pas imposée (`throwOnApiVersionMismatch: false`) : seuls des champs stables sont lus (parcours complet vérifié avec des événements rendus en `2019-12-03`, signature et désérialisation avec `2026-11-18.endive` ; les endpoints déclarés en `2026-06-24.dahlia` restent à confirmer au premier don réel).
3. **Idempotence** : un événement déjà présent dans `ProcessedStripeEvents` est acquitté (`200`) et ignoré. Sinon, ses effets et la ligne `ProcessedStripeEvent` sont enregistrés dans le **même** `SaveChanges` ; un doublon concurrent bute sur l'index unique `IX_ProcessedStripeEvents_EventId` et est ignoré. Les événements non gérés sont aussi enregistrés puis ignorés. L'audit métier n'est écrit qu'après validation.
4. **Traitement** par type d'événement :

| Événement | Effet |
|---|---|
| `checkout.session.completed` | Retrouve la `Donation` par `StripeSessionId` (introuvable : avertissement, rien d'autre). Renseigne les références Stripe (client, PaymentIntent, abonnement) et l'e-mail s'il manquait. **Ne passe en `Completed` que si `payment_status` vaut `paid` ou `no_payment_required`** (un moyen différé, ex. SEPA, reste `Pending`). Donation d'un utilisateur : `SupporterSince` (si vide), y compris quand le `Customer` est réutilisé ; `StripeCustomerId` du compte rattaché seulement s'il est vide et que l'e-mail de session correspond (insensible à la casse). Audit `DONATION_COMPLETED` |
| `checkout.session.async_payment_succeeded` | Même traitement que ci-dessus (paiement différé confirmé) |
| `checkout.session.async_payment_failed` | Donation `Pending` passée en `Failed`. Audit `DONATION_FAILED` |
| `checkout.session.expired` | Session abandonnée ou expirée : donation `Pending` passée en `Cancelled` |
| `customer.subscription.deleted` | Donation la plus récente portant cet `StripeSubscriptionId` : passe en `Cancelled`. Audit `DONATION_SUBSCRIPTION_CANCELLED` |
| `charge.refunded` | Donation portant ce `StripePaymentIntentId` (PaymentIntent absent : ignoré). Remboursement **total** : `Refunded`, audit `DONATION_REFUNDED` ; **partiel** : statut inchangé, audit `DONATION_PARTIALLY_REFUNDED` |
| `charge.dispute.created` | Audit `DONATION_DISPUTED` seulement (le litige se traite dans le tableau de bord Stripe) |
| Autres | Journal `Debug`, aucun effet |

`AuditLogMiddleware` exclut la route du webhook ; la trace passe par l'audit métier ci-dessus.

## Modèle de données

Détail général dans le [modèle de données](../architecture/modele-de-donnees.md).

| Table (entité) | Champs clés |
|---|---|
| `Donations` (`Donation`) | `Id`, `UserId?` (FK vers l'utilisateur, `SET NULL` à la suppression du compte), `Email` (254), `AmountCents`, `Currency` (3, `EUR`), `Type`, `Status`, `StripeSessionId` (255, **index unique**), `StripePaymentIntentId?`, `StripeSubscriptionId?`, `StripeCustomerId?`, `CreatedAt`, `CompletedAt?` |
| `ProcessedStripeEvents` (`ProcessedStripeEvent`) | `Id`, `EventId` (255, **index unique**), `EventType` (100), `ProcessedAt` |
| `Users` (colonnes ajoutées) | `StripeCustomerId?`, `SupporterSince?` |

`Type` : `oneshot`, `subscription_monthly`, `subscription_yearly`. `Status` : `pending`, `completed`, `failed`, `refunded`, `cancelled` (stockés en `snake_case` minuscule via `SnakeCaseLowerEnumConverter`). Le statut `failed` n'est produit que par `checkout.session.async_payment_failed` (une carte refusée laisse la session ouverte, qui expire ensuite en `cancelled`). `HasActiveSubscription` (liste des dons) vaut vrai pour une donation `Completed` portant un `StripeSubscriptionId`.

## Configuration

Section `Stripe`, absente de `appsettings.template.json` : à ajouter hors conteneur ; en conteneur, `compose.yaml` mappe les variables du stack. Table exhaustive : [variables d'environnement](../demarrage/variables-environnement.md).

| Variable stack | Clé | Défaut | Rôle |
|---|---|---|---|
| `STRIPE_SECRET_KEY` | `Stripe:SecretKey` | vide | Clé API (secret) ; mode **test** en local et staging, **live** en production. Clé restreinte recommandée : *Checkout Sessions* et *Customer portal* en écriture suffisent (création de session, réutilisation du `Customer`, portail) |
| `STRIPE_WEBHOOK_SECRET` | `Stripe:WebhookSecret` | vide | Secret de signature du endpoint (`whsec_...`, secret) |
| `PUBLIC_SITE_URL` | `App:BaseUrl` | **requis** | Base des URL de retour du Checkout et du portail (aucune URL Stripe à configurer) |
| (hors compose) | `Stripe:MinAmountCents` | `100` | Borne basse (centimes) |
| (hors compose) | `Stripe:MaxAmountCents` | `50000` | Borne haute (centimes) |

Environnements :

| Environnement | Clés Stripe |
|---|---|
| Local | Vides par défaut (`.env.example`) : checkout, portail et webhook répondent `503`, l'historique et le statut de soutien restent servis |
| Staging | Clé du **mode test** et secret du endpoint de test `https://test.modding.pvzf-almanac.com/api/donation/webhook` |
| Production | Clé **live** et secret du endpoint `https://modding.pvzf-almanac.com/api/donation/webhook` ; secrets au coffre, jamais en clair (voir [DEVOPS-SECRETS](../DEVOPS-SECRETS.md)) |

Côté Stripe, un endpoint par environnement, `<PUBLIC_SITE_URL>/api/donation/webhook`, abonné exactement aux sept événements traités : `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `checkout.session.async_payment_failed`, `checkout.session.expired`, `customer.subscription.deleted`, `charge.refunded`, `charge.dispute.created`. Activer aussi le portail client dans le tableau de bord (sinon `POST /api/donation/portal` échoue côté Stripe). Le compte Stripe est partagé avec d'autres projets : ne pas toucher à leurs endpoints, et noter que les endpoints live sont limités à trois versions d'API distinctes.

## Sécurité

- **Webhook** : voir la section dédiée (taille bornée, signature, idempotence) et [sécurité](../architecture/securite.md).
- **Anti-détournement de compte** : e-mail du client ignoré pour un connecté ; e-mail anonyme refusé s'il appartient à un compte ; rattachement du `StripeCustomerId` conditionné à l'égalité des e-mails (évite la pollution de boîte et le détournement de client Stripe via le webhook).
- **Pas de donnée de carte** côté site ; seules des références Stripe sont stockées.
- **Limites de débit** par route (voir tableau des endpoints) ; le webhook n'en a pas (authentifié par signature).
- **Audit** : création de session, complétion, annulation d'abonnement et remboursement sont journalisés.
- **Secrets** : jamais dans le dépôt ; en cas de fuite, régénérer la clé et le secret de webhook côté Stripe puis mettre à jour le coffre.

## Tester en local

1. Utiliser une clé **de test** Stripe dans `STRIPE_SECRET_KEY` (voir `.env.example`) ; les URL de retour suivent `PUBLIC_SITE_URL`.
2. Relayer les webhooks avec la Stripe CLI :

   ```bash
   stripe login
   stripe listen --forward-to http://localhost:8080/api/donation/webhook \
     --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.async_payment_failed,checkout.session.expired,customer.subscription.deleted,charge.refunded,charge.dispute.created
   # affiche un secret whsec_... : le poser dans STRIPE_WEBHOOK_SECRET puis recréer le conteneur API
   ```

3. Lancer un don depuis `/<lang>/donation` ; carte de test `4242 4242 4242 4242` (date future, CVC quelconque). Retour sur `/<lang>/donation/success`, la donation passe en `completed` et `SupporterSince` est posé (vérifiable dans `/<lang>/donation/history` en connecté). Carte `4000 0000 0000 0002` : refus affiché par Stripe, donation `pending` jusqu'à l'expiration de la session (`cancelled`).
4. Rejouer ou simuler un événement : `stripe trigger checkout.session.completed` (sans `Donation` correspondante, l'API journalise `Session ... introuvable en DB` : comportement attendu) ; renvoyer le même événement (`stripe events resend <evt_id>`) pour constater l'idempotence (`Événement Stripe ... déjà traité, ignoré.`). `stripe listen --latest` rend les événements dans la dernière version d'API.
5. Vérifier les rejets : requête sans `Stripe-Signature` (`400`), avec signature erronée (`401`), corps de plus de 64 KiB (`400`), secrets vides (`503`).
6. Le secret `whsec_...` de la CLI diffère de celui du endpoint du tableau de bord : un mauvais secret donne systématiquement `401`.

Tests automatisés : `StripeService` expose deux points de contact réseau surchargeables (`CreateSessionAsync`, `CreatePortalSessionAsync`) et reçoit `IStripeWebhookVerifier` ; `StripeWebhookFixtures` signe de vrais en-têtes `Stripe-Signature`, ce qui couvre vérification, tolérance et traitement de chaque événement sans compte Stripe ; voir [tests](../qualite/tests.md).

## Limites connues

- **Renouvellements d'abonnement non suivis** : `invoice.paid` n'est pas géré ; un abonnement ne produit qu'une ligne `Donation` (le premier paiement), pas une ligne par échéance.
- **Abonnement résilié** : `customer.subscription.deleted` passe la donation payée en `Cancelled`, qui sort alors du total de l'historique. Distinguer « payé » et « abonnement terminé » demande une colonne dédiée (migration).
- **Annulation d'abonnement** appliquée à la seule donation la plus récente portant l'identifiant d'abonnement.
- **Badge non révoqué** : un remboursement ou un litige ne retire pas `SupporterSince`.
- **Oracle d'existence de compte** : le refus `Connectez-vous pour utiliser cette adresse.` révèle qu'un e-mail a un compte (limité à 10 essais par heure).
- **Pas d'e-mail applicatif** : aucun reçu n'est envoyé par le site ; activer les reçus e-mail dans le tableau de bord Stripe.
- **Webhook perdu** : une donation payée dont le webhook n'est jamais traité reste `pending` ; Stripe réessaie plusieurs jours, un rejeu manuel est possible depuis le tableau de bord.
- **Bornes dupliquées** : 100 et 50 000 centimes sont codés en dur dans le front et configurables côté back ; changer `Stripe:MaxAmountCents` exige aussi de modifier `DonationComponent`.
- **Devise unique** (EUR) et libellés de produit en français non localisés.

## Évolutions en cours

Dernière vérification : parcours complet en mode test (don unique, abonnement, portail, refus, abandon, remboursement, rejeu) le 12/12/2026, branche `fix/stripe-verification`.

---

Pages liées : [Backend](../architecture/backend.md) · [Sécurité](../architecture/securite.md) · [Référence API](../architecture/reference-api.md) · [Configuration](../demarrage/configuration.md) · [Variables d'environnement](../demarrage/variables-environnement.md) · [Secrets (DevOps)](../DEVOPS-SECRETS.md) · [Tests](../qualite/tests.md)
