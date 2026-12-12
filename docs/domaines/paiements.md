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
    F->>A: "POST /api/donation/checkout {amountCents, type, email?}"
    A->>S: "Session Checkout (payment ou subscription)"
    S-->>A: "session.id + url"
    A->>A: "Donation (Pending) enregistrée"
    A-->>F: "{ url }"
    F->>S: "redirection (window.location)"
    U->>S: "paiement sur la page Stripe"
    S-->>U: "redirection SuccessUrl ou CancelUrl"
    S->>A: "POST /api/donation/webhook (checkout.session.completed)"
    A->>A: "signature, idempotence, Donation = Completed"
    Note over A: "lie le client Stripe et SupporterSince si l'e-mail correspond"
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
| E-mail (anonyme) | Obligatoire, format valide, et **refusé s'il appartient à un compte existant** (`Connectez-vous pour utiliser cette adresse.`) |
| Client Stripe | Réutilisé (`Customer`) si le compte a déjà un `StripeCustomerId`, sinon `CustomerEmail` |
| Métadonnées de session | `userId` (vide si anonyme), `type` |
| Persistance | Ligne `Donation` en `Pending` créée à la volée, avec l'identifiant de session ; journal d'audit `DONATION_SESSION_CREATED` |

Les erreurs métier (`ArgumentException`, `InvalidOperationException`) sont traduites en `400` par le `GlobalExceptionHandler` avec leur message ; `UnauthorizedAccessException` en `401`.

## Webhook

`POST /api/donation/webhook`, seule surface d'écriture non authentifiée du site ; durcie en quatre temps :

1. **Charge bornée** : rejet `400` (`Payload trop volumineux.`) si `Content-Length` dépasse **64 KiB** ; la lecture du corps est de plus plafonnée à la borne + 1 même sans longueur fiable (pas de mise en mémoire non bornée).
2. **Signature obligatoire** : en-tête `Stripe-Signature` absent : `400` (`Signature manquante.`). Présent mais invalide : `EventUtility.ConstructEvent` échoue avec `Stripe:WebhookSecret`, l'exception devient `UnauthorizedAccessException`, soit `401`. La version d'API n'est pas imposée (`throwOnApiVersionMismatch: false`) : seuls des champs stables sont lus.
3. **Idempotence** : l'identifiant d'événement est cherché dans `ProcessedStripeEvents` ; un rejeu est acquitté (`200`) et ignoré. Après traitement, l'identifiant et le type sont persistés. Les événements non gérés sont aussi enregistrés puis ignorés.
4. **Traitement** par type d'événement :

| Événement | Effet |
|---|---|
| `checkout.session.completed` | Retrouve la `Donation` par `StripeSessionId` (introuvable : avertissement, rien d'autre). Passe en `Completed`, renseigne `CompletedAt`, `StripeCustomerId`, `StripePaymentIntentId`, `StripeSubscriptionId`. Si la donation a un utilisateur **et** que l'e-mail de la session correspond (insensible à la casse) à celui du compte : `SupporterSince` (si vide) et `StripeCustomerId` du compte (si vide). Sinon avertissement et aucun rattachement. Audit `DONATION_COMPLETED` |
| `customer.subscription.deleted` | Donation la plus récente portant cet `StripeSubscriptionId` : passe en `Cancelled`. Audit `DONATION_SUBSCRIPTION_CANCELLED` |
| `charge.refunded` | Donation portant ce `StripePaymentIntentId` : passe en `Refunded`. Audit `DONATION_REFUNDED` |
| Autres | Journal `Debug`, aucun effet |

Une requête webhook est elle-même tracée par `AuditLogMiddleware` (voir [limites](#limites-connues)).

## Modèle de données

Détail général dans le [modèle de données](../architecture/modele-de-donnees.md).

| Table (entité) | Champs clés |
|---|---|
| `Donations` (`Donation`) | `Id`, `UserId?` (FK vers l'utilisateur, `SET NULL` à la suppression du compte), `Email` (254), `AmountCents`, `Currency` (3, `EUR`), `Type`, `Status`, `StripeSessionId` (255, **index unique**), `StripePaymentIntentId?`, `StripeSubscriptionId?`, `StripeCustomerId?`, `CreatedAt`, `CompletedAt?` |
| `ProcessedStripeEvents` (`ProcessedStripeEvent`) | `Id`, `EventId` (255, **index unique**), `EventType` (100), `ProcessedAt` |
| `Users` (colonnes ajoutées) | `StripeCustomerId?`, `SupporterSince?` |

`Type` : `oneshot`, `subscription_monthly`, `subscription_yearly`. `Status` : `pending`, `completed`, `failed`, `refunded`, `cancelled` (stockés en `snake_case` minuscule via `SnakeCaseLowerEnumConverter`). Le statut `failed` est défini mais aucun gestionnaire ne le produit aujourd'hui. `HasActiveSubscription` (liste des dons) vaut vrai pour une donation `Completed` portant un `StripeSubscriptionId`.

## Configuration

Section `Stripe`, absente de `appsettings.template.json` : à ajouter hors conteneur ; en conteneur, `compose.yaml` mappe les variables du stack. Table exhaustive : [variables d'environnement](../demarrage/variables-environnement.md).

| Variable stack | Clé | Défaut | Rôle |
|---|---|---|---|
| `STRIPE_SECRET_KEY` | `Stripe:SecretKey` | vide | Clé API secrète (secret) ; clé de **test** (`sk_test_...`) en local et staging |
| `STRIPE_WEBHOOK_SECRET` | `Stripe:WebhookSecret` | vide | Secret de signature du endpoint (`whsec_...`, secret) |
| `STRIPE_SUCCESS_URL` | `Stripe:SuccessUrl` | vide | URL de retour de succès, ex. `https://<site>/fr/donation/success` |
| `STRIPE_CANCEL_URL` | `Stripe:CancelUrl` | vide | URL de retour d'abandon ; dérive aussi l'URL de retour du portail |
| (hors compose) | `Stripe:MinAmountCents` | `100` | Borne basse (centimes) |
| (hors compose) | `Stripe:MaxAmountCents` | `50000` | Borne haute (centimes) |

Environnements :

| Environnement | Clés Stripe |
|---|---|
| Local | Vides par défaut (`.env.example`) : seul le parcours de don est indisponible |
| Staging | Clés du **mode test** Stripe et secret de webhook du endpoint de test |
| Production | Clés live ; secrets au coffre, jamais en clair (voir [DEVOPS-SECRETS](../DEVOPS-SECRETS.md)) |

Le portail de facturation retire de `CancelUrl` sa query string, puis remplace `/cancel` par `/history` pour construire son URL de retour : garder `CancelUrl` de la forme `.../donation/cancel`.

Côté Stripe : déclarer un endpoint `https://<site>/api/donation/webhook` abonné à `checkout.session.completed`, `customer.subscription.deleted` et `charge.refunded`, et activer le portail client dans le tableau de bord (sinon `POST /api/donation/portal` échoue côté Stripe).

## Sécurité

- **Webhook** : voir la section dédiée (taille bornée, signature, idempotence) et [sécurité](../architecture/securite.md).
- **Anti-détournement de compte** : e-mail du client ignoré pour un connecté ; e-mail anonyme refusé s'il appartient à un compte ; rattachement du `StripeCustomerId` conditionné à l'égalité des e-mails (évite la pollution de boîte et le détournement de client Stripe via le webhook).
- **Pas de donnée de carte** côté site ; seules des références Stripe sont stockées.
- **Limites de débit** par route (voir tableau des endpoints) ; le webhook n'en a pas (authentifié par signature).
- **Audit** : création de session, complétion, annulation d'abonnement et remboursement sont journalisés.
- **Secrets** : jamais dans le dépôt ; en cas de fuite, régénérer la clé et le secret de webhook côté Stripe puis mettre à jour le coffre.

## Tester en local

1. Utiliser des clés **de test** Stripe et renseigner `STRIPE_SECRET_KEY`, `STRIPE_SUCCESS_URL=http://localhost:8080/fr/donation/success` et `STRIPE_CANCEL_URL=http://localhost:8080/fr/donation/cancel` dans l'environnement du stack (voir `.env.example`).
2. Relayer les webhooks avec la Stripe CLI :

   ```bash
   stripe login
   stripe listen --forward-to http://localhost:8080/api/donation/webhook
   # affiche un secret whsec_... : le poser dans STRIPE_WEBHOOK_SECRET puis recréer le conteneur API
   ```

3. Lancer un don depuis `/fr/donation` ; carte de test `4242 4242 4242 4242` (date future, CVC quelconque). Le `checkout.session.completed` est relayé et la donation passe en `completed` (vérifiable dans `/fr/donation/history` en connecté).
4. Rejouer ou simuler un événement : `stripe trigger checkout.session.completed` (sans `Donation` correspondante, l'API journalise `Session ... introuvable en DB` : comportement attendu) ; renvoyer le même événement (`stripe events resend <evt_id>`) pour constater l'idempotence (`Event ... déjà traité, ignoré.`).
5. Vérifier les rejets : requête sans `Stripe-Signature` (`400`), avec signature erronée (`401`), corps de plus de 64 KiB (`400`).
6. Le secret `whsec_...` de la CLI diffère de celui du endpoint du tableau de bord : un mauvais secret donne systématiquement `401`.

Tests automatisés : `StripeService` expose deux points de contact réseau surchargeables (`CreateSessionAsync`, `CreatePortalSessionAsync`), couvrant la logique métier sans compte Stripe ; voir [tests](../qualite/tests.md).

## Limites connues

- **Sans `Stripe:SecretKey`**, le constructeur de `StripeService` lève : tout endpoint `api/donation/*` (le contrôleur reçoit le service) répond `400` avec `Stripe:SecretKey manquant`, y compris `my-donations` et `supporter-status`. `WebhookSecret`, `SuccessUrl` et `CancelUrl` manquants échouent de la même façon au moment de leur usage.
- **Renouvellements d'abonnement non suivis** : `invoice.paid` n'est pas géré ; un abonnement ne produit qu'une ligne `Donation` (le premier paiement), pas une ligne par échéance.
- **Pas de gestion de l'échec** : ni `checkout.session.expired` ni `payment_intent.payment_failed` ne sont traités ; une session abandonnée reste `pending` indéfiniment (statut `failed` jamais écrit).
- **Annulation d'abonnement** appliquée à la seule donation la plus récente portant l'identifiant d'abonnement.
- **Webhook perdu** : une donation payée dont le webhook n'est jamais traité reste `pending` ; Stripe réessaie plusieurs jours, un rejeu manuel est possible depuis le tableau de bord.
- **Bornes dupliquées** : 100 et 50 000 centimes sont codés en dur dans le front et configurables côté back ; changer `Stripe:MaxAmountCents` exige aussi de modifier `DonationComponent`.
- **URLs de retour** : fixées par environnement (`STRIPE_SUCCESS_URL`, `STRIPE_CANCEL_URL`), donc dans une langue unique (les exemples `.env.staging.example` et `.env.prod.example` pointent vers `/fr/`) ; elles ne suivent pas la langue du donateur.
- **Audit du webhook** : `AuditLogMiddleware` exclut `/api/stripe/webhook`, alors que la vraie route est `/api/donation/webhook` : les appels du webhook sont donc audités (anonymes).
- **Devise unique** (EUR) et libellés de produit en français non localisés.

## Évolutions en cours

Dernière vérification : commit cee2b8b.

---

Pages liées : [Backend](../architecture/backend.md) · [Sécurité](../architecture/securite.md) · [Référence API](../architecture/reference-api.md) · [Configuration](../demarrage/configuration.md) · [Variables d'environnement](../demarrage/variables-environnement.md) · [Secrets (DevOps)](../DEVOPS-SECRETS.md) · [Tests](../qualite/tests.md)
