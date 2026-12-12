# Secrets du pipeline CI/CD (infra-vps)

Référence des secrets GitHub Actions de `.github/workflows/ci.yml`. Les valeurs ne
vivent jamais dans le dépôt : source de vérité = le coffre (`coffre`, SOPS + age),
d'où se dérivent les fichiers locaux, d'où se dérivent les secrets GitHub.

```
coffre  ──deployer──▶  .env.staging / .env.prod  ──scripts/setup-secrets.sh──▶  secrets GitHub
                                                                                    │
                                                         _deploy.yml ──ssh──▶  <PATH>/.env sur l'hôte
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

Environnements GitHub utilisés par `_deploy.yml` : `staging` et `production` (créés
automatiquement au premier run ; y ajouter une règle d'approbation si voulu).

### Ce que le pipeline impose au dotenv

`_deploy.yml` retire du secret toute ligne `COMPOSE_FILE` / `IMAGE_TAG` et écrit :

| Cible | `COMPOSE_FILE` | `IMAGE_TAG` |
|---|---|---|
| staging | `compose.yaml:compose.deploy.yaml` | `staging` |
| prod | `compose.yaml:compose.deploy.yaml:compose.sauvegarde.yaml` | `prod` |

### Variables de sauvegarde (prod)

`ENV_PROD` doit contenir `BACKUP_AGE_RECIPIENT`, `BACKUP_ROLE_PASSWORD`,
`BACKUP_S3_ACCESS_KEY_ID` et `BACKUP_S3_SECRET_ACCESS_KEY` : `compose.sauvegarde.yaml`
les exige (`:?`), la livraison prod échoue sans elles. Détail et facultatives :
`docs/SAUVEGARDES.md`. La clé privée age correspondante n'est jamais déployée (coffre,
projet `PVZ-Modding-Tutorial-Web-secrets`).

### Contraintes sur les valeurs

- `POSTGRES_PASSWORD` : `[A-Za-z0-9_-]` (inséré dans la chaîne de connexion Npgsql).
- `BACKUP_ROLE_PASSWORD` : `[A-Za-z0-9_-]{16,}` (contrat infra-vps) ; le même dans
  `SAUVEGARDE_PVZF_MOT_DE_PASSE` d'infra-vps.
- `JWT_KEY` : 32 octets aléatoires minimum, différent par environnement
  (`coffre generer PVZ-Modding-Tutorial-Web .env.prod JWT_KEY`).
- `CADDY_DOMAINS` : le premier domaine sert à la vérification publique
  `https://<domaine>/healthz` en fin de déploiement.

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
conserver (JWT, SMTP, Stripe) : cf. `docs/BASCULE-INFRA-VPS.md`.

## Prérequis côté hôte

- infra-vps déployé : réseaux `edge` (et `sauvegardes` pour la prod) présents, Caddy
  en marche. Le déploiement échoue sinon, sans rien créer.
- Docker + plugin compose >= 2.24 (`!reset` dans `compose.deploy.yaml`), `git`, et
  `age` si `BACKUP_AGE_RECIPIENT` est renseigné.
- DNS A/AAAA des domaines vers le VPS **avant** le premier déploiement (émission ACME
  par Caddy).
- Images GHCR : publiques une fois le dépôt public ; sinon le login éphémère du
  déploiement suffit.
