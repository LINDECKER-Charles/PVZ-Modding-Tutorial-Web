# Configs Apache (vhosts) — templates versionnés

Templates des virtual hosts du projet `pvzf-modding`. Les valeurs spécifiques à l'environnement
(domaines, ports, chemins) sont externalisées en placeholders `${VAR}` et injectées au
déploiement depuis des **GitHub Secrets** (rendu `envsubst` côté CI dans `deploy-infra-pvzf-modding.yml`).

> Les `*.conf` rendus ne sont pas versionnés (cf. `.gitignore`). Seuls les `*.conf.template` le sont.
> **Garde-fou** : `${APACHE_LOG_DIR}` n'est jamais dans l'allowlist `envsubst` (résolu par Apache au runtime).

## Mapping templates → sites Apache

| Template | Site déployé | Rôle |
|---|---|---|
| `pvzf-modding-test.conf.template` | `/etc/apache2/sites-enabled/pvzf-modding-test.conf` | test :80 → redirige HTTPS |
| `pvzf-modding-test-le-ssl.conf.template` | `/etc/apache2/sites-enabled/pvzf-modding-test-le-ssl.conf` | test :443 → proxy SSR + /api + /uploads |
| `pvzf-modding-prod.conf.template` | `/etc/apache2/sites-enabled/pvzf-modding-prod.conf` | prod :80 → redirige HTTPS |
| `pvzf-modding-prod-le-ssl.conf.template` | `/etc/apache2/sites-enabled/pvzf-modding-prod-le-ssl.conf` | prod :443 → proxy SSR + /api + /uploads |

## Secrets GitHub à créer

`Settings → Secrets and variables → Actions → New repository secret`

| Secret | Rôle |
|---|---|
| `APACHE_PVZF_MODDING_TEST_DOMAIN` | domaine test (vhosts :80 et :443) |
| `APACHE_PVZF_MODDING_TEST_FRONT_PORT` | port SSR Angular test (`ProxyPass /`) |
| `APACHE_PVZF_MODDING_TEST_BACK_PORT` | port back .NET test (`ProxyPass /api`) |
| `APACHE_PVZF_MODDING_TEST_DEPLOY_DIR` | répertoire de déploiement test (WorkingDirectory systemd) |
| `APACHE_PVZF_MODDING_PROD_DOMAIN` | domaine prod (vhosts :80 et :443) |
| `APACHE_PVZF_MODDING_PROD_FRONT_PORT` | port SSR Angular prod (`ProxyPass /`) |
| `APACHE_PVZF_MODDING_PROD_BACK_PORT` | port back .NET prod (`ProxyPass /api`) |
| `APACHE_PVZF_MODDING_PROD_DEPLOY_DIR` | répertoire de déploiement prod (WorkingDirectory systemd) |

### Secrets existants réutilisés

| Secret | Rôle |
|---|---|
| `VPS_IP` | Hôte SSH cible |
| `VPS_USER` | Utilisateur SSH |
| `SSH_PRIVATE_KEY` | Clé privée de déploiement |

## Prérequis VPS : sudoers (NOPASSWD pour `VPS_USER`)

Le déploiement utilise `sudo` sans TTY :

```
<VPS_USER> ALL=(root) NOPASSWD: /bin/cp, /usr/bin/install, /usr/sbin/apache2ctl, /bin/systemctl reload apache2, /bin/systemctl daemon-reload, /bin/systemctl restart *
```

## Ordre de mise en place

1. **Premier déploiement (serveur vierge, sans certificat)** : la pipeline applique le vhost `:80` et
   **diffère** le vhost `-le-ssl` (cf. garde certbot dans `deploy-infra-pvzf-modding.yml` : si
   `/etc/letsencrypt/live/<domain>/fullchain.pem` est absent, le vhost HTTPS est *skippé* au lieu de
   faire échouer `configtest`). La pipeline reste donc verte.
2. `boiler-auth cert` — bootstrap **initial** du certificat (`certbot --apache`, idempotent), le vhost
   `:80` étant déjà en place pour le challenge HTTP-01.
3. Apply suivant du `-le-ssl` (auto au prochain run de pipeline, ou `boiler-auth upload`) — le cert
   existe désormais, le vhost HTTPS est appliqué. Le template pointe vers les chemins `letsencrypt/live`
   standard, donc réappliquer n'efface jamais le certificat.
