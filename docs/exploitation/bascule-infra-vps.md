# Bascule Apache + systemd -> conteneurs sur infra-vps

Runbook de migration d'un environnement (staging puis prod) de l'ancien hébergement
(Apache en reverse proxy, services systemd, Postgres et `wwwroot/uploads` sur l'hôte)
vers le stack Docker servi par l'edge partagé d'infra-vps.

Rien ici n'est automatisé : chaque étape touche un hôte et se fait à la main, dans
l'ordre. Staging d'abord, prod ensuite.

## 0. Prérequis

- [ ] infra-vps déployé sur l'hôte cible (`docker network ls` montre `edge`,
      `observability`, `sauvegardes` ; `docker compose -f /opt/edge/compose.yaml ps`).
- [ ] Si Apache tourne sur ce même hôte : il occupe 80/443, incompatibles avec Caddy.
      Le retirer (étape 5) avant que infra-vps ne prenne ces ports.
- [ ] Secrets posés (`docs/DEVOPS-SECRETS.md`), `.env.<cible>` au coffre.
- [ ] Postgres source : noter sa version majeure (`psql -c 'select version()'`). Le
      stack cible tourne en Postgres 18 ; la restauration d'un dump d'une version
      antérieure est supportée.

## 1. Reprendre la configuration existante

Depuis `appsettings.<Env>.json` de l'ancien hôte (ou le secret
`APPSETTINGS_*_JSON`), reporter dans `.env.<cible>` via le coffre :

| appsettings | dotenv |
|---|---|
| `App:JWTKey` / `JWTIssuer` / `JWTAudience` | `JWT_KEY` / `JWT_ISSUER` / `JWT_AUDIENCE` (mêmes valeurs = sessions conservées) |
| `Stripe:*` | `STRIPE_*` |
| `App:BaseUrl` | `PUBLIC_SITE_URL` |

Le mot de passe Postgres est nouveau (`coffre generer`) : la base cible est un
conteneur neuf.

La messagerie ne se reprend pas : l'ancien serveur SMTP est abandonné au profit de la
boîte Hostinger, dont les clés `SMTP_*` et `CONTACT_ADMIN_EMAIL` sont déjà au coffre
(cf. `docs/DEVOPS-SECRETS.md`, section Messagerie).

## 2. Premier déploiement (base vide)

Pousser `dev` (staging) ou merger `test` -> `main` (prod). Le déploiement crée le
projet `pvzf-modding-<cible>`, applique les migrations sur une base vide et lève le
stack. La vérification publique échoue tant que le DNS pointe sur l'ancien hôte :
attendu à ce stade si le DNS n'a pas encore basculé.

## 3. Geler l'ancien environnement et copier les données

Sur l'ancien hôte :

```bash
sudo systemctl stop pvzf-modding-back-<env> pvzf-modding-front-<env>   # plus d'écriture
pg_dump -Fc -h localhost -U <user> <base> > pvzf-<env>.dump
tar -C <DEPLOY_DIR>/wwwroot -czf uploads-<env>.tgz uploads
```

`<DEPLOY_DIR>` : `/var/www/pvzf-modding-test` ou `/var/www/pvzf-modding` (le back y est
publié à plat). Vérifier aussi `<DEPLOY_DIR>/uploads`, emplacement historique préservé
par l'ancien pipeline : le fusionner dans l'archive s'il contient des fichiers.

Transférer les deux fichiers sur l'hôte cible (scp), puis, dans `<PATH>` :

```bash
docker compose stop api web-ssr nginx
docker compose exec -T postgres sh -c \
  'pg_restore --clean --if-exists --no-owner -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < pvzf-<env>.dump
docker run --rm -v pvzf-modding-<cible>_uploads:/dst -v "$PWD":/src alpine \
  sh -c 'tar -xzf /src/uploads-<env>.tgz -C /tmp && cp -a /tmp/uploads/. /dst/ && chown -R 1654:1654 /dst'
docker compose up -d --wait
```

`1654` est l'UID non-root de l'image .NET (`$APP_UID`). Supprimer ensuite les fichiers
de dump/archive en clair des deux hôtes.

## 4. DNS

Pointer les enregistrements A/AAAA du domaine vers le VPS infra-vps (TTL bas
préalablement). Caddy émet le certificat au premier accès. Contrôle :

```bash
curl -fsS https://<domaine>/healthz
curl -fsS https://<domaine>/api/i18n/languages
```

## 5. Retirer l'ancien hébergement

Sur l'ancien hôte, une fois le trafic confirmé sur le nouveau :

```bash
sudo systemctl disable --now pvzf-modding-back-<env> pvzf-modding-front-<env>
sudo a2dissite pvzf-modding-<env>.conf pvzf-modding-<env>-le-ssl.conf && sudo systemctl reload apache2
```

Puis supprimer les secrets GitHub de l'ancien pipeline (`docs/DEVOPS-SECRETS.md`).

## 6. Sauvegardes hors hôte (prod)

Runbook complet : `docs/SAUVEGARDES.md`. Le calque `compose.sauvegarde.yaml` rattache
Postgres au réseau `sauvegardes` (alias `pvzf-modding-prod-postgres`) et configure
l'API (archives chiffrées vers le bucket `pvzf-sauvegardes`). Côté base, rien à la
main : `migrate` crée `backup_run` et pose le rôle `pvzf_modding_sauvegarde` depuis
`BACKUP_ROLE_PASSWORD`. Côté infra-vps : déclarer la base `pvzf` (`SAUVEGARDE_PVZF_*`,
`SAUVEGARDE_BASES`, `SAUVEGARDE_JOURNAL_PAR_BASE`, `BASES_ATTENDUES`,
`BASES_D_APPLICATIONS`) avec le même mot de passe, **après** la première livraison
qui pose le rôle. Sans ces deux moitiés, l'alerte `SauvegardeEnRetard` sonne.

## Retour arrière

Tant que l'étape 5 n'est pas faite : repointer le DNS vers l'ancien hôte et relancer
ses services systemd. Les écritures faites entre-temps sur le nouveau stack sont à
reporter à la main.
