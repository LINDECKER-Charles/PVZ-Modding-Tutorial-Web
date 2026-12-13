[Documentation](../README.md) › Variables d'environnement

# Variables d'environnement

*Pour les développeurs et les opérateurs. Référence exhaustive, environ 10 min de lecture.*

Toutes les variables lues par la pile Docker Compose (`compose.yaml`, `compose.override.yaml`, `compose.deploy.yaml`, `compose.sauvegarde.yaml`) et déclarées dans les modèles `.env.example`, `.env.staging.example` et `.env.prod.example`. Cette page ne contient **aucune valeur secrète** : seulement des noms, des rôles et des défauts publics.

- [Comment la configuration circule](#comment-la-configuration-circule)
- [Légende des tableaux](#légende-des-tableaux)
- [Pilotage de la pile](#pilotage-de-la-pile)
- [Application et origine publique](#application-et-origine-publique)
- [Base de données](#base-de-données)
- [Authentification (JWT)](#authentification-jwt)
- [E-mails (SMTP)](#e-mails-smtp)
- [Paiements (Stripe)](#paiements-stripe)
- [Serveur MCP](#serveur-mcp)
- [Sauvegardes (production)](#sauvegardes-production)
- [Variables posées par la pile elle-même](#variables-posées-par-la-pile-elle-même)
- [Réglages avancés sans variable dédiée](#réglages-avancés-sans-variable-dédiée)
- [Outillage de test](#outillage-de-test)
- [Vérifier que cette page est complète](#vérifier-que-cette-page-est-complète)

---

## Comment la configuration circule

```mermaid
flowchart LR
    subgraph Sources
        L[".env<br/>(local, copie de .env.example)"]
        S["Secret GitHub ENV_STAGING<br/>(modèle .env.staging.example)"]
        P["Secret GitHub ENV_PROD<br/>(modèle .env.prod.example)"]
    end
    D["_deploy.yml<br/>écrit le .env de l'hôte<br/>impose COMPOSE_FILE et IMAGE_TAG"]
    C["docker compose<br/>interpolation des variables"]
    subgraph Conteneurs
        API["api / migrate<br/>variables ASP.NET Core<br/>(séparateur __)"]
        SSR["web-ssr<br/>PVZF_* et NG_ALLOWED_HOSTS"]
        PG["postgres<br/>POSTGRES_*"]
        NX["nginx<br/>labels Caddy"]
    end
    L --> C
    S --> D
    P --> D
    D --> C
    C --> API
    C --> SSR
    C --> PG
    C --> NX
```

- **Local** : `cp .env.example .env`, puis `docker compose up -d --build`. Le `.env` est ignoré par git ; ses valeurs sont jetables et propres au poste.
- **Staging et production** : le dotenv complet de l'hôte est stocké dans un secret GitHub (`ENV_STAGING`, `ENV_PROD`), posé par `scripts/setup-secrets.sh`. Le job `_deploy.yml` l'écrit dans le répertoire du projet sur l'hôte et y **impose** `COMPOSE_FILE` et `IMAGE_TAG` (toute valeur venue du secret est écartée). Procédure et contraintes de valeurs : [Secrets du pipeline](../DEVOPS-SECRETS.md).
- **API** : aucune `appsettings*.json` dans l'image. Les variables `Section__Cle` de `compose.yaml` deviennent les clés `Section:Cle` d'ASP.NET Core ; leur sens est détaillé dans la [référence de configuration](configuration.md).
- **Hors Docker** (API lancée par `dotnet run`) : ces variables ne servent pas ; on renseigne les mêmes clés dans `appsettings.Development.json`, voir [Installation](installation.md).

## Légende des tableaux

| Colonne | Sens |
|---|---|
| **Défaut** | Valeur appliquée par `compose*.yaml` quand la variable est absente. « **requis** » : la pile refuse de démarrer sans elle (`${VAR:?}`). « vide » : la fonctionnalité correspondante est désactivée. |
| **Environnements** | **L** = local (`.env.example`), **S** = staging (`.env.staging.example`), **P** = production (`.env.prod.example`). Une lettre indique que le modèle déclare la variable ; « P (calque) » signale une variable lue uniquement par `compose.sauvegarde.yaml`. |
| **Secret** | **oui** : à garder hors de git et hors des journaux, à faire tourner en cas de fuite. |

---

## Pilotage de la pile

| Variable | Rôle | Défaut | Environnements | Secret |
|---|---|---|---|---|
| `COMPOSE_PROJECT_NAME` | Nom du projet Compose (`pvzf-modding-staging`, `pvzf-modding-prod`). Le suffixe `-staging` soumet la pile à la veille d'infra-vps. | `pvzf-modding` (clé `name:` de `compose.yaml`) | S, P | non |
| `COMPOSE_FILE` | Calques appliqués : `compose.yaml:compose.deploy.yaml` (staging), `+ :compose.sauvegarde.yaml` (production). Absent en local, ce qui charge `compose.override.yaml`. | imposé par `_deploy.yml` | S, P (imposé) | non |
| `REGISTRY` | Préfixe des images (`<registre>/api`, `/web-ssr`, `/nginx`). Requis par `compose.deploy.yaml`. | `pvzf-modding` (local) ; requis en S/P | S, P | non |
| `IMAGE_TAG` | Étiquette des images tirées ou construites. Staging et production : SHA complet de la révision déployée, imposé par `_deploy.yml` (images immuables construites une fois, jamais reconstruites). | `local` ; requis en S/P | S, P (imposé) | non |
| `APP_REVISION` | Argument de build des trois images : révision git inscrite dans le label OCI `org.opencontainers.image.revision` et dans la variable `APP_REVISION` des conteneurs. Fourni par `_build.yml`. | `local` | build CI | non |
| `PVZF_HTTP_PORT` | Port hôte publié pour nginx par `compose.override.yaml` (seul calque qui publie un port). | `8080` | L | non |
| `CADDY_DOMAINS` | Domaines servis par l'edge Caddy d'infra-vps (label `caddy` de nginx, séparés par des virgules). Alimente aussi `NG_ALLOWED_HOSTS` du SSR ; le premier domaine sert au contrôle `/healthz` après déploiement. Requis par `compose.deploy.yaml`. | vide ; requis en S/P | S, P | non |

## Application et origine publique

| Variable | Rôle | Défaut | Environnements | Secret |
|---|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | Environnement ASP.NET Core de `api` et `migrate`. `Development` : migrations et compte E2E semés au démarrage, cookies non `Secure`. `Test` (staging) et `Production` : pas de seed, cookies `Secure`. | `Production` | L, S, P | non |
| `PUBLIC_SITE_URL` | Origine publique du site. Devient `App__BaseUrl` (CORS, liens des e-mails) et `PVZF_SITE_URL` du SSR (URLs absolues, canonical, sitemaps). | **requis** | L, S, P | non |
| `APP_NAME` | Nom affiché de l'application (`App__Name` : e-mails, journaux). Sert de nom d'expéditeur quand `SMTP_FROM_NAME` est vide. | `PVZF-Modding` | S, P | non |
| `SEO_INDEXABLE` | Indexation par les moteurs (`PVZF_SEO_INDEXABLE` du SSR). Seule la valeur `true` indexe ; toute autre valeur produit `noindex` (meta et `X-Robots-Tag`) et un `robots.txt` en `Disallow: /`. `true` en production uniquement. Voir [SEO](../domaines/seo.md). | `false` | L, S, P | non |

## Base de données

| Variable | Rôle | Défaut | Environnements | Secret |
|---|---|---|---|---|
| `POSTGRES_DB` | Nom de la base créée par `postgres` et utilisée dans `ConnectionStrings__DefaultConnection`. | `pvzf_modding` | L, S, P | non |
| `POSTGRES_USER` | Propriétaire de la base, même usage. | `pvzf_modding` | L, S, P | non |
| `POSTGRES_PASSWORD` | Mot de passe de ce propriétaire. Caractères `[A-Za-z0-9_-]` uniquement : il est inséré tel quel dans la chaîne de connexion. | **requis** | L, S, P | oui |

La chaîne de connexion complète (`Host=pvzf-modding-postgres;Port=5432;…`) est construite par `compose.yaml` : l'hôte est l'alias réseau privé du service `postgres`.

## Authentification (JWT)

| Variable | Rôle | Défaut | Environnements | Secret |
|---|---|---|---|---|
| `JWT_KEY` | Clé de signature HS256 des jetons d'accès (`App__JWTKey`). 32 octets aléatoires minimum, propre à chaque environnement. La changer déconnecte tout le monde. | **requis** | L, S, P | oui |
| `JWT_ISSUER` | Claim `iss` (`App__JWTIssuer`). Lors de la bascule depuis l'ancien hébergement, reprendre la valeur d'origine pour ne pas invalider les sessions. | `pvzf-modding` | L, S, P | non |
| `JWT_AUDIENCE` | Claim `aud` (`App__JWTAudience`). Même remarque. | `pvzf-modding` | L, S, P | non |

## E-mails (SMTP)

Sans `SMTP_HOST`, aucun e-mail ne part : chaque envoi est journalisé « SMTP non configuré » et le reste de l'application fonctionne. Détails : [E-mails](../domaines/e-mails.md).

| Variable | Rôle | Défaut | Environnements | Secret |
|---|---|---|---|---|
| `SMTP_HOST` | Serveur SMTP (`EmailSettings__Host`), `smtp.hostinger.com` en staging et production. | vide (envois désactivés) | L, S, P | non |
| `SMTP_PORT` | Port SMTP (`EmailSettings__Port`). `465` = TLS implicite. | `465` | S, P | non |
| `SMTP_USE_SSL` | `true` : TLS implicite sur 465, STARTTLS obligatoire sur tout autre port. `false` : STARTTLS obligatoire (refusé sur 465). Aucun mode ne retombe en clair. | `true` | S, P | non |
| `SMTP_USERNAME` | Adresse complète de la boîte qui s'authentifie (`EmailSettings__Username`). Sert d'expéditeur quand `SMTP_FROM_ADDRESS` est vide. | vide | L, S, P | non |
| `SMTP_PASSWORD` | Mot de passe de cette boîte (`EmailSettings__Password`). | vide | L, S, P | oui |
| `SMTP_FROM_NAME` | Nom d'expéditeur (`EmailSettings__FromName`). Vide : `APP_NAME`. | vide | S, P | non |
| `SMTP_FROM_ADDRESS` | Adresse d'expéditeur (`EmailSettings__FromAddress`). Doit appartenir à la boîte authentifiée (exigence Hostinger). Vide : `SMTP_USERNAME`. | vide | S, P | non |
| `CONTACT_ADMIN_EMAIL` | Destinataire des messages du formulaire de contact (`Contact__AdminEmails__0`) ; l'adresse du visiteur part en `Reply-To`, jamais en `From`. Vide : notification ignorée et journalisée. | vide | S, P | non |

## Paiements (Stripe)

Facultatif : sans ces variables, seul le parcours de don est indisponible. Détails : [Paiements](../domaines/paiements.md).

| Variable | Rôle | Défaut | Environnements | Secret |
|---|---|---|---|---|
| `STRIPE_SECRET_KEY` | Clé d'API Stripe (`Stripe__SecretKey`). Clé de **test** en local et en staging, **live** en production (clé restreinte : *Checkout Sessions* et *Customer portal* en écriture). Vide : checkout, portail et webhook en `503`. | vide | L, S, P | oui |
| `STRIPE_WEBHOOK_SECRET` | Secret de signature du endpoint `<PUBLIC_SITE_URL>/api/donation/webhook` (`Stripe__WebhookSecret`). Les URL de retour du Checkout dérivent de `PUBLIC_SITE_URL`. | vide | L, S, P | oui |

## Serveur MCP

Connexion d'une IA par les administrateurs, coupée par défaut. Détails : [Serveur MCP](../MCP.md).

| Variable | Rôle | Défaut | Environnements | Secret |
|---|---|---|---|---|
| `MCP_ENABLED` | Interrupteur du point d'accès `/api/mcp` (`Mcp__Enabled`). `false` : 404 sur le point d'accès ; la gestion des jetons reste disponible dans l'admin. `.env.example` l'active pour essayer en local. | `false` | L, S, P | non |
| `MCP_MAX_TOKEN_LIFETIME_DAYS` | Durée de vie maximale d'un jeton MCP, en jours (`Mcp__MaxTokenLifetimeDays`). L'expiration est obligatoire. | `90` | L, S, P | non |

## Sauvegardes (production)

Lues par le calque `compose.sauvegarde.yaml`, appliqué en production seulement (exception : `BACKUP_AGE_RECIPIENT`, aussi lu par le script de déploiement). L'identité age privée qui déchiffre les archives (`BACKUP_AGE_IDENTITY` dans le stockage de secrets de l'équipe) n'est **jamais** une variable de la pile : elle reste hors de l'hôte. Procédures, rôles et restauration : [Sauvegardes hors hôte](../SAUVEGARDES.md).

| Variable | Rôle | Défaut | Environnements | Secret |
|---|---|---|---|---|
| `BACKUP_AGE_RECIPIENT` | Clé **publique** age (`age1…`). Chiffre le dump pré-migration de `_deploy.yml` et les archives de l'API (`Backup__AgeRecipient`). La clé privée ne va jamais sur l'hôte. Requise par le calque ; facultative en staging (sans elle, pas de dump pré-migration). | **requis** (calque) | S, P | non |
| `BACKUP_ROLE_NAME` | Rôle PostgreSQL de lecture utilisé par la sauvegarde nocturne d'infra-vps, créé ou mis à jour par `migrate` (`Backup__Role__Name`). | `pvzf_modding_sauvegarde` | P (calque) | non |
| `BACKUP_ROLE_PASSWORD` | Mot de passe de ce rôle, posé par `migrate` sous forme de vérificateur SCRAM ; même valeur côté infra-vps. `[A-Za-z0-9_-]{16,}`. | **requis** (calque) | P | oui |
| `BACKUP_ENABLED` | Active la passe nocturne applicative de l'API (`Backup__Enabled`). L'instantané manuel n'en dépend pas. | `true` | P (calque) | non |
| `BACKUP_ENVIRONMENT` | Préfixe des objets dans le bucket (`Backup__Environment`) : un environnement ne voit ni n'élague les archives d'un autre. | `prod` | P (calque) | non |
| `BACKUP_SCHEDULE_HOUR_UTC` | Heure UTC de la passe nocturne, après celle d'infra-vps (2 h UTC). | `3` | P (calque) | non |
| `BACKUP_NIGHTLY_DATABASE` | Inclut aussi la base dans la passe nocturne de l'API. `true` seulement là où infra-vps ne sauvegarde pas la base. | `false` | P (calque) | non |
| `BACKUP_RETENTION_DAYS` | Âge au-delà duquel une archive courante est élaguée. | `30` | P (calque) | non |
| `BACKUP_JOURNAL_BASE` | Identifiant de la base dans le journal de sauvegarde d'infra-vps (colonne `base`), lu par l'onglet admin Sauvegardes. | `pvzf` | P (calque) | non |
| `BACKUP_S3_SERVICE_URL` | Point d'accès S3 (Scaleway). | `https://s3.fr-par.scw.cloud` | P (calque) | non |
| `BACKUP_S3_REGION` | Région S3. | `fr-par` | P (calque) | non |
| `BACKUP_S3_BUCKET` | Bucket des archives. | `pvzf-sauvegardes` | P (calque) | non |
| `BACKUP_S3_ACCESS_KEY_ID` | Identifiant de la clé IAM limitée au bucket. Expire au bout d'un an. | **requis** (calque) | P | oui |
| `BACKUP_S3_SECRET_ACCESS_KEY` | Secret de cette clé. | **requis** (calque) | P | oui |

---

## Variables posées par la pile elle-même

Fixées dans `compose.yaml` ou dans les Dockerfiles ; elles ne se règlent pas par le dotenv. Les connaître aide au diagnostic.

| Variable | Service | Valeur | Rôle |
|---|---|---|---|
| `ConnectionStrings__DefaultConnection` | api, migrate | construite depuis `POSTGRES_*` | Chaîne de connexion EF Core / Npgsql. |
| `App__SystemLogsPath` | api, migrate | `logs/system/app-.log` | Journaux Serilog roulants (volume `logs`). |
| `App__LogsPath` | api, migrate | `logs/audit/` | Journal d'audit (volume `logs`). |
| `ForwardedHeaders__KnownNetworks__0..2` | api, migrate | `10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16` | Réseaux dont les en-têtes `X-Forwarded-*` sont crus : nginx est le seul appelant, sur un réseau Docker privé. |
| `ASPNETCORE_HTTP_PORTS` | api (image) | `8080` | Port Kestrel dans le conteneur. |
| `DOTNET_RUNNING_IN_CONTAINER` | api (image) | `true` | Indicateur standard .NET. |
| `APP_REVISION` | api, web-ssr (image) | argument de build | Révision git de l'image. |
| `PVZF_SITE_URL` | web-ssr | `PUBLIC_SITE_URL` | Origine publique résolue à l'exécution par le build `docker` ; le serveur refuse de démarrer sans elle. |
| `PVZF_API_ORIGIN` | web-ssr | `http://pvzf-modding-api:8080` | API interne appelée pendant le rendu serveur. |
| `PVZF_SEO_INDEXABLE` | web-ssr | `SEO_INDEXABLE` | Voir [SEO](../domaines/seo.md). |
| `NG_ALLOWED_HOSTS` | web-ssr | `CADDY_DOMAINS` | Hôtes acceptés par Angular 22 en plus de celui de `PVZF_SITE_URL` et du loopback ; tout autre `Host` reçoit 400. |
| `NODE_OPTIONS` | web-ssr | `--max-old-space-size=384` | Plafond du tas Node, cohérent avec la limite mémoire du calque de déploiement. |
| `NODE_ENV` | web-ssr (image) | `production` | Mode Node. |
| `PORT` | web-ssr (image) | `4000` | Port du serveur Express SSR. |
| `POSTGRES_DB` / `POSTGRES_USER` / `POSTGRES_PASSWORD` | postgres | depuis le dotenv | Initialisation de l'image officielle `postgres:18-alpine`. |

## Réglages avancés sans variable dédiée

Ces clés ont un défaut sûr dans le code et aucune variable dans les modèles. Pour les modifier en conteneur, ajouter la variable ASP.NET Core correspondante au bloc `x-api-environment` de `compose.yaml` (par exemple `Mcp__RequestsPerMinute`) ; hors Docker, les renseigner dans `appsettings.Development.json`. Sens et bornes : [Configuration](configuration.md).

| Clé .NET | Défaut | Rôle |
|---|---|---|
| `Auth:SessionMaxAgeDays` | `30` (1 à 365) | Durée de vie absolue d'une session, comptée depuis la connexion : la rotation du refresh token (7 jours) ne la prolonge pas ; au-delà, reconnexion. |
| `EmailSettings:TimeoutSeconds` | `30` (5 à 300) | Durée maximale d'un envoi complet. |
| `Stripe:MinAmountCents` / `Stripe:MaxAmountCents` | `100` / `50000` | Bornes d'un don. |
| `Mcp:DefaultTokenLifetimeDays` | `30` | Durée proposée par défaut dans l'admin. |
| `Mcp:MaxActiveTokensPerOwner` | `10` | Jetons actifs par administrateur. |
| `Mcp:RequestsPerMinute` / `Mcp:WriteCallsPerMinute` | `120` / `30` | Débits par jeton. |
| `Backup:LateAfterHours` | `26` | Seuil d'alerte « sauvegarde en retard » de l'onglet admin. |
| `Backup:PgDumpPath` / `Backup:AgePath` / `Backup:WorkDirectory` | `pg_dump` / `age` / dossier temporaire | Outils et répertoire de travail des archives. |
| `E2e:TestUser:Email` / `E2e:TestUser:Password` | compte `e2e@local.test` | Compte semé en `Development` uniquement (`DevelopmentSeeder`). |

## Outillage de test

Lues par les suites de test, jamais par la pile. Détails : [Exécution des tests](../qualite/execution-des-tests.md) et [`load-tests/README.md`](../../load-tests/README.md).

| Variable | Outil | Rôle |
|---|---|---|
| `PVZF_E2E_EMAIL` / `PVZF_E2E_PASSWORD` | Playwright | Compte vérifié des parcours authentifiés (ignorés sans lui). `test-e2e.ps1` injecte le compte semé quand l'API locale répond. |
| `PVZF_E2E_ADMIN_EMAIL` / `PVZF_E2E_ADMIN_PASSWORD` | Playwright (contraste) | Compte modérateur ou plus pour sonder le back-office. |
| `PVZF_E2E_API` | Playwright | URL de l'API (défaut `http://localhost:5050`). |
| `PVZF_E2E_BASE_URL` | Playwright | Front déjà lancé à cibler (sinon Playwright démarre le serveur de développement). |
| `BASE_URL`, `MAX_VUS`, `HOLD`, `TOKEN`, `CONNECTIONS`, `HOLD_SECONDS` | k6 | Cible et paliers des scénarios de charge. |

---

## Vérifier que cette page est complète

Chaque variable interpolée par Compose ou déclarée dans un modèle doit figurer ci-dessus :

```bash
{ grep -ohE '\$\{[A-Z_][A-Z0-9_]*' compose*.yaml | tr -d '${'; \
  grep -hoE '^[A-Z_][A-Z0-9_]*=' .env*.example | tr -d '='; } | sort -u
```

---

*Dernière vérification : commit `d9c40d6`.*


[Documentation](../README.md) · [Configuration](configuration.md) · [Installation](installation.md) · [Secrets du pipeline](../DEVOPS-SECRETS.md)
