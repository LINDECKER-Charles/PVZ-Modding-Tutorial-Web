[Documentation](README.md) › Secrets du pipeline CI/CD

# Secrets du pipeline CI/CD (infra-vps)

Référence des secrets GitHub Actions de `.github/workflows/ci.yml`. Les valeurs ne
vivent jamais dans le dépôt : source de vérité = le coffre (`coffre`, SOPS + age),
d'où se dérivent les fichiers locaux, d'où se dérivent les secrets GitHub.

```
coffre  ──deployer──>  .env.staging / .env.prod  ──scripts/setup-secrets.sh──>  secrets GitHub
                                                                                    │
                                                         _deploy.yml ──ssh──>  <PATH>/.env sur l'hôte
```

## Secrets à poser

| Secret | Requis | Contenu |
|---|---|---|
| `ENV_STAGING` | oui | `.env.staging` entier (modèle `.env.staging.example`) |
| `STAGING_SSH_KEY` | oui | clé privée SSH de déploiement (OpenSSH/PEM) |
| `STAGING_HOST` | oui | IP ou FQDN du VPS infra-vps |
| `STAGING_PATH` | oui | dossier du projet sur l'hôte, ex. `/opt/pvzf-modding-staging` |
| `STAGING_SSH_USER` | non | utilisateur SSH (`root` par défaut) |
| `STAGING_SSH_KNOWN_HOSTS` | recommandé | lignes `known_hosts` de l'hôte ; sans lui, `ssh-keyscan` au déploiement (avertissement) |
| `ENV_PROD` | oui | `.env.prod` entier (modèle `.env.prod.example`) |
| `PROD_SSH_KEY` | oui | idem staging |
| `PROD_HOST` | oui | idem staging |
| `PROD_PATH` | oui | ex. `/opt/pvzf-modding-prod` |
| `PROD_SSH_USER` | non | idem staging |
| `PROD_SSH_KNOWN_HOSTS` | recommandé | idem staging |

`GITHUB_TOKEN` est automatique : il pousse et retague les images sur GHCR, et sert de
jeton éphémère au `docker login ghcr.io` de l'hôte pendant le déploiement (déconnexion
en fin de job).

Environnements GitHub utilisés par `_deploy.yml` : `staging` et `production`. Ils sont
créés au premier run ; **`production` doit porter une règle d'approbation** (réviseurs
requis, branche `main` seule) : c'est elle qui retient le déploiement prod jusqu'à
validation humaine. Réglages complets : [CI/CD § Réglages GitHub](exploitation/ci-cd.md#github-settings-to-apply-once-the-repository-is-public).

### Ce que le pipeline impose au dotenv

[`_deploy.yml`](../.github/workflows/_deploy.yml) retire du secret toute ligne `COMPOSE_FILE` / `IMAGE_TAG` et écrit :

| Cible | `COMPOSE_FILE` | `IMAGE_TAG` |
|---|---|---|
| staging | `compose.yaml:compose.deploy.yaml` | SHA complet de la révision déployée |
| prod | `compose.yaml:compose.deploy.yaml:compose.sauvegarde.yaml` | SHA complet de la révision déployée |

L'hôte tourne donc toujours sur des images immuables `:<sha>` ; les tags mobiles
(`:staging`, `:staging-validated`, `:prod`, `:latest`) ne sont posés qu'après un
déploiement réussi et ne servent qu'à la lecture humaine et à la promotion.

**Validation avant tout envoi.** Le dotenv reconstitué passe par
[`scripts/ci/env-contract.mjs`](../scripts/ci/env-contract.mjs) (`--target staging|prod`) puis
par `docker compose config` sur le runner : une clé requise absente, un `SEO_INDEXABLE`
différent de `true` en prod, une clé de sauvegarde manquante ou un format invalide font
échouer le job avant la première connexion SSH. Les mêmes règles valident les modèles
`.env*.example` à chaque PR. Aucune valeur n'est jamais affichée. Une clé qu'aucun fichier
compose ne consomme plus fait aussi échouer la validation (faute de frappe ou clé morte) :
`STRIPE_SUCCESS_URL` et `STRIPE_CANCEL_URL`, retirées, sont à supprimer de `ENV_STAGING` /
`ENV_PROD` avant la première livraison.

### Variables de sauvegarde (prod)

`ENV_PROD` doit contenir `BACKUP_AGE_RECIPIENT`, `BACKUP_ROLE_PASSWORD`,
`BACKUP_S3_ACCESS_KEY_ID` et `BACKUP_S3_SECRET_ACCESS_KEY` : `compose.sauvegarde.yaml`
les exige (`:?`), la livraison prod échoue sans elles. Détail et facultatives :
[`SAUVEGARDES.md`](SAUVEGARDES.md). La clé privée age correspondante n'est jamais déployée (coffre,
projet `PVZ-Modding-Tutorial-Web-secrets`).

### Contraintes sur les valeurs

- `POSTGRES_PASSWORD` : `[A-Za-z0-9_-]` (inséré dans la chaîne de connexion Npgsql).
- `BACKUP_ROLE_PASSWORD` : `[A-Za-z0-9_-]{16,}` (contrat infra-vps) ; le même dans
  `SAUVEGARDE_PVZF_MOT_DE_PASSE` d'infra-vps.
- `JWT_KEY` : 32 octets aléatoires minimum, différent par environnement
  (`coffre generer PVZ-Modding-Tutorial-Web .env.prod JWT_KEY`).
- `MCP_ENABLED` : `false` par défaut ; `true` ouvre `/api/mcp` aux jetons émis par les administrateurs ([`MCP.md`](MCP.md)).
- `CADDY_DOMAINS` : le premier domaine sert à la vérification publique
  `https://<domaine>/healthz` en fin de déploiement.
- `SEO_INDEXABLE` : `true` dans `.env.prod` uniquement (le compose la transmet au SSR sous le nom `PVZF_SEO_INDEXABLE`). Absente ou toute autre valeur
  (staging, local) : `noindex` sur chaque page (meta + `X-Robots-Tag`) et `robots.txt`
  en `Disallow: /`. L'oublier en prod désindexe le site entier.

## Rollback

Redéployer une révision antérieure **est** le rollback : Actions › CI/CD › *Run workflow*
depuis `main`, cible `staging` ou `prod`, révision = SHA voulu (la précédente est l'avant-dernière
ligne de `.deploy/revisions` sur l'hôte). Le job vérifie que les images `:<sha>` existent,
redéploie les fichiers compose **et** les images de ce commit, puis repose les tags mobiles.
Prod : même approbation que la livraison normale. Portée : les révisions construites par ce
pipeline (contrat dotenv et images `:<sha>`) ; une révision plus ancienne est refusée avec un
message explicite.

Limite : les migrations EF ne redescendent pas. Un rollback n'est sûr que si la migration
livrée entre-temps est rétrocompatible (étendre puis contracter : colonne ajoutée nullable,
suppression dans une livraison ultérieure). Sinon, restaurer le dump pré-migration chiffré
de `.deploy/backups/` ([SAUVEGARDES.md](SAUVEGARDES.md)) avant de redéployer l'ancienne révision.

## Poser les secrets

```bash
coffre deployer PVZ-Modding-Tutorial-Web          # .env.staging / .env.prod depuis le coffre
gh auth login                                      # scope repo
STAGING_HOST=<vps> PROD_HOST=<vps> bash scripts/setup-secrets.sh
gh secret list
```

Le script pose aussi `*_SSH_KNOWN_HOSTS` par `ssh-keyscan` : comparer l'empreinte
affichée par `ssh-keygen -lf <(ssh-keyscan <vps>)` à celle de l'hôte avant de s'y fier.

## Secrets de l'ancien pipeline (Apache + systemd) à supprimer après bascule

`APPSETTINGS_TEST_JSON`, `APPSETTINGS_PRODUCTION_JSON`, `SSH_PRIVATE_KEY`, `VPS_IP`,
`VPS_USER`, `APACHE_PVZF_MODDING_{TEST,PROD}_{DOMAIN,DEPLOY_DIR,FRONT_PORT,BACK_PORT}`.

Reprendre d'abord dans `.env.prod` les valeurs de `APPSETTINGS_PRODUCTION_JSON` à
conserver (JWT, Stripe) : cf. [`bascule-infra-vps.md`](exploitation/bascule-infra-vps.md). Les anciennes valeurs SMTP ne
se reprennent pas : la messagerie passe par la boîte Hostinger (section suivante).

## Messagerie (SMTP Hostinger)

Les e-mails (vérification de compte, réinitialisation de mot de passe, notification du
formulaire de contact) partent de la boîte Hostinger dédiée du domaine (`<adresse de la boîte>`).
Détails applicatifs : [`domaines/e-mails.md`](domaines/e-mails.md).
Clés présentes au coffre dans `.env.staging` **et** `.env.prod` :

| Clé | Secret | Valeur / rôle |
|---|---|---|
| `SMTP_HOST` | non | `smtp.hostinger.com` |
| `SMTP_PORT` | non | `465` |
| `SMTP_USE_SSL` | non | `true` : TLS implicite dès la connexion |
| `SMTP_USERNAME` | non | adresse complète de la boîte |
| `SMTP_PASSWORD` | **oui** | mot de passe de la boîte |
| `SMTP_FROM_NAME` | non | nom affiché : `PVZF-Modding` (prod), `Test PVZF-Modding` (staging) |
| `CONTACT_ADMIN_EMAIL` | non | destinataire des notifications du formulaire de contact |

`SMTP_FROM_ADDRESS` reste absent : l'expéditeur est alors `SMTP_USERNAME`. N'y mettre
qu'une adresse de la boîte authentifiée (ou l'un de ses alias) : un From étranger peut
être refusé par le serveur et casse l'alignement SPF/DKIM exigé par DMARC. L'adresse
saisie par un visiteur du formulaire de contact va en `Reply-To`, jamais en `From`.

Port 465 plutôt que 587 : c'est le réglage recommandé par Hostinger, et le TLS implicite
(RFC 8314) chiffre la session avant tout échange, sans fenêtre de déclassement STARTTLS.
Le code refuse dans tous les cas un canal non chiffré. Repli possible si 465 est filtré :
`SMTP_PORT=587` + `SMTP_USE_SSL=false` (STARTTLS obligatoire).

Délivrabilité du domaine d'envoi (DNS publics, relevés le 12/12/2026) :

| Enregistrement | État |
|---|---|
| MX | `mx1.hostinger.com` (5), `mx2.hostinger.com` (10) |
| SPF | `v=spf1 include:_spf.mail.hostinger.com ~all` |
| DKIM | sélecteur de signature `hostingermail1` (TXT, clé RSA) ; `hostingermail-a` (CNAME, clé), `-b` et `-c` (clé vide) |
| DMARC | `v=DMARC1; p=none`, sans `rua` : aucun rapport, aucune politique appliquée |

Envoi réel vérifié le 12/12/2026 par le formulaire de contact (boîte vers elle-même) :
`From: Test PVZF-Modding <<adresse de la boîte>>`, soumission ESMTPSA en TLS 1.3,
`Authentication-Results` : `spf=pass`, `dkim=pass` (`s=hostingermail1`), `dmarc=pass`.

Reste à faire côté DNS : ajouter `rua=mailto:<boîte de rapports>` au DMARC, observer
quelques semaines, puis passer à `p=quarantine` ; durcir le SPF en `-all` une fois
confirmé que seul Hostinger émet pour le domaine.

## Prérequis côté hôte

- infra-vps déployé : réseaux `edge` (et `sauvegardes` pour la prod) présents, Caddy
  en marche. Le déploiement échoue sinon, sans rien créer.
- Docker + plugin compose >= 2.24 (`!reset` dans `compose.deploy.yaml`), `git`, et
  `age` si `BACKUP_AGE_RECIPIENT` est renseigné.
- DNS A/AAAA des domaines vers le VPS **avant** le premier déploiement (émission ACME
  par Caddy).
- Images GHCR : publiques une fois le dépôt public ; sinon le login éphémère du
  déploiement suffit.
