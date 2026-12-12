[Documentation](README.md) › Sauvegardes

# Sauvegardes hors hôte

Production uniquement (calque `compose.sauvegarde.yaml`). Staging n'a pas de copie
hors hôte : ses données se recréent.

## Deux mécanismes, deux responsables

| Quoi | Qui | Quand | Où | Chiffrement |
|---|---|---|---|---|
| Base (`pg_dump -Fc`) | infra-vps, stack `sauvegardes` | chaque nuit, 2 h UTC | dépôt restic **de l'hôte** (projet Scaleway `sauvegardes`) | restic (`RESTIC_PASSWORD`) |
| Médias (`uploads/`, tar.gz) | l'API | chaque nuit, `Backup__ScheduleHourUtc` (3 h UTC) | bucket `pvzf-sauvegardes`, préfixe `prod/` | age, clé publique seule sur l'hôte |
| Instantané base + médias | l'API, onglet admin « Sauvegardes » | à la demande (SUPER_ADMIN) | idem | idem |
| Dump pré-migration | `_deploy.yml` | à chaque livraison | `.deploy/backups/` sur l'hôte | idem (`BACKUP_AGE_RECIPIENT`) |

Pourquoi ce partage :

- **La base reste chez infra-vps.** Planification, rétention, test de restauration
  mensuel, métriques et alerte `SauvegardeEnRetard` y existent déjà et valent pour
  toutes les bases. Le dépôt de l'hôte vit dans un autre projet Scaleway que la clé
  de l'API : une API compromise ne peut rien contre les sauvegardes nocturnes de
  la base.
- **Les médias, seule l'application les voit** (volume `uploads`, monté dans l'API) ;
  infra-vps ne sauvegarde que des bases.
- **L'instantané à la demande** sert avant une opération risquée (migration lourde,
  purge, import) sans accès à l'hôte.
- **age, clé publique seule sur l'hôte** : l'API chiffre mais ne peut pas déchiffrer.
  Ni téléchargement ni restauration depuis l'interface : un compte admin volé ne
  peut ni lire ni écraser des données par ce biais.

## Ressources Scaleway (organisation, région `fr-par`)

| Ressource | Nom | Détail |
|---|---|---|
| Projet | `PVZ-Modding-Tutorial-Web` | ne contient que ce bucket |
| Bucket | `pvzf-sauvegardes` | créé par `infra-vps/sauvegardes/scaleway-bucket.sh` : versionnage, Object Lock **COMPLIANCE 30 jours**, versions non courantes expirées à 31 jours, multipart abandonnés à 7 jours |
| Application IAM | `pvzf-sauvegardes-app` | politique `pvzf-sauvegardes-app-objets` : `ObjectStorageObjectsRead`, `ObjectStorageObjectsWrite`, `ObjectStorageObjectsDelete`, sur ce seul projet |
| Clé API | de `pvzf-sauvegardes-app`, projet préféré `PVZ-Modding-Tutorial-Web` | `BACKUP_S3_ACCESS_KEY_ID` / `BACKUP_S3_SECRET_ACCESS_KEY` ; **expire un an après sa création (décembre 2027)** |

Sous verrouillage COMPLIANCE, une suppression ne pose qu'un marqueur : chaque version
reste lisible 30 jours (même pour l'administrateur de l'organisation), puis
disparaît au cycle de vie suivant. Une clé de l'API volée ne détruit donc rien de
moins de 30 jours.

## Archives de l'application

Clé d'objet : `{env}/{aaaa}/{MM}/{aaaaMMjjTHHmmssZ}-{nuit|manuelle}-{base|medias}.{dump|tar.gz}.age`

- `base` : `pg_dump --format=custom --no-statistics` (client 18 de l'image API) ;
- `medias` : tar.gz PAX de `wwwroot/uploads`, entrées préfixées `uploads/` ;
- chiffrement en flux (`pg_dump | age`, `tar | age`) vers un fichier temporaire
  supprimé après envoi ; rien de lisible ne touche le disque.

Rétention (`Backup__RetentionDays`, 30) : à chaque passe, les archives plus vieilles
sont supprimées, **sauf la plus récente de chaque contenu**, gardée quel que soit son
âge. Une seule passe à la fois (nocturne ou manuelle) ; la passe manuelle tourne en
arrière-plan (202) et l'interface la suit.

## Variables (`.env.prod`, coffre)

| Variable | Requis | Rôle |
|---|---|---|
| `BACKUP_AGE_RECIPIENT` | oui | clé publique age (`age1…`) ; sert aussi aux dumps pré-migration |
| `BACKUP_S3_ACCESS_KEY_ID`, `BACKUP_S3_SECRET_ACCESS_KEY` | oui | clé de `pvzf-sauvegardes-app` |
| `BACKUP_ROLE_PASSWORD` | oui | mot de passe du rôle `pvzf_modding_sauvegarde`, `[A-Za-z0-9_-]{16,}` ; le même côté infra-vps |
| `BACKUP_ENABLED` | non | `true` ; `false` coupe la passe nocturne (l'instantané reste possible) |
| `BACKUP_ENVIRONMENT` | non | `prod` : préfixe des clés d'objet |
| `BACKUP_SCHEDULE_HOUR_UTC` | non | `3` (après la passe infra-vps de 2 h) |
| `BACKUP_NIGHTLY_DATABASE` | non | `false` : la nuit, l'API n'archive que les médias (la base est chez infra-vps) |
| `BACKUP_RETENTION_DAYS` | non | `30` |
| `BACKUP_JOURNAL_BASE` | non | `pvzf` : identifiant de la base dans le journal infra-vps |
| `BACKUP_S3_SERVICE_URL`, `BACKUP_S3_REGION`, `BACKUP_S3_BUCKET` | non | `https://s3.fr-par.scw.cloud`, `fr-par`, `pvzf-sauvegardes` |
| `BACKUP_ROLE_NAME` | non | `pvzf_modding_sauvegarde` |

Les quatre requises sont en `${…:?}` : un `ENV_PROD` qui ne les a pas fait échouer le
déploiement avant toute recréation. La clé privée age **n'est jamais sur l'hôte** :
coffre, projet `PVZ-Modding-Tutorial-Web-secrets`, fichier `.env.sauvegarde-age`,
clé `BACKUP_AGE_IDENTITY` (jamais déployée).

## Rôle de sauvegarde

Posé par `migrate` à chaque livraison (`BackupRoleProvisioner`), selon le contrat
infra-vps (`APPLICATIONS.md` §7) : `LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE
NOREPLICATION NOBYPASSRLS CONNECTION LIMIT 2`, seul membre de `pg_read_all_data`,
`INSERT` sur les neuf colonnes de `public.backup_run` et rien d'autre (ni `UPDATE` ni
`DELETE`). Le mot de passe est posé en vérificateur SCRAM calculé par l'application
(jamais en clair dans le SQL ni les logs), et seulement s'il a changé : changer
`BACKUP_ROLE_PASSWORD` puis livrer suffit à le faire tourner (et le reporter côté
infra-vps).

## Onglet « Sauvegardes » (`/admin/backups`)

SUPER_ADMIN seulement (garde front + `[Authorize(Roles = SUPER_ADMIN)]`).

- Fraîcheur de la base et des médias : la copie réussie la plus récente, toutes
  sources confondues (journal infra-vps, archives de l'application) ; « en retard »
  au-delà de 26 h, ou sans copie.
- Dernière passe de l'application, archives du bucket (100 plus récentes), journal
  infra-vps (30 dernières lignes de `backup_run`), dernier test de restauration.
- Instantané : `POST /api/admin/backups/run`, 4 par heure et par utilisateur, 409 si
  une passe tourne déjà. Audit : `ADMIN_BACKUP_TRIGGERED` au déclenchement, puis
  `ADMIN_BACKUP_COMPLETED` ou `ADMIN_BACKUP_FAILED`.

`repository_bytes` des lignes `retention`/`check` est la taille du dépôt restic
**de l'hôte**, toutes bases confondues.

## Restaurer

### Clés nécessaires (poste d'administration, jamais l'hôte)

```bash
coffre copier PVZ-Modding-Tutorial-Web-secrets .env.sauvegarde-age BACKUP_AGE_IDENTITY
# coller dans un fichier protégé, puis vider le presse-papier
umask 077; powershell.exe -c Get-Clipboard > identite.txt   # ou pbpaste > identite.txt
```

Accès au bucket : la clé de l'application (`coffre copier PVZ-Modding-Tutorial-Web
.env.prod BACKUP_S3_ACCESS_KEY_ID` / `…SECRET_ACCESS_KEY`), ou une clé en lecture
seule créée pour l'occasion.

### Une archive de l'application

```bash
export AWS_ACCESS_KEY_ID=... AWS_SECRET_ACCESS_KEY=...
S3="docker run --rm -e AWS_ACCESS_KEY_ID -e AWS_SECRET_ACCESS_KEY -e AWS_DEFAULT_REGION=fr-par \
    -v $PWD:/w -w /w amazon/aws-cli --endpoint-url https://s3.fr-par.scw.cloud"
$S3 s3 ls s3://pvzf-sauvegardes/prod/ --recursive | tail
$S3 s3 cp s3://pvzf-sauvegardes/prod/2026/12/<horodatage>-manuelle-base.dump.age .
$S3 s3 cp s3://pvzf-sauvegardes/prod/2026/12/<horodatage>-manuelle-medias.tar.gz.age .

age -d -i identite.txt -o base.dump   <horodatage>-manuelle-base.dump.age
age -d -i identite.txt -o medias.tar.gz <horodatage>-manuelle-medias.tar.gz.age
pg_restore -l base.dump | head        # contrôle : en-tête PGDMP, liste des objets
tar -tzf medias.tar.gz | head
```

Une archive supprimée (marqueur) se relit pendant 30 jours : `s3api
list-object-versions --prefix prod/…`, puis `s3api get-object --version-id …`.

Sur l'hôte, dans `PROD_PATH`, API arrêtée (les écritures concurrentes n'auraient
aucun sens) :

```bash
docker compose stop api
docker compose exec -T postgres sh -c 'pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" \
  --clean --if-exists --no-owner --exit-on-error' < base.dump
docker compose run --rm --no-deps -T --entrypoint sh -u 0 api \
  -c 'tar -xzf - -C /app/wwwroot && chown -R app:app /app/wwwroot/uploads' < medias.tar.gz
docker compose up -d --wait
```

`migrate` repose le rôle de sauvegarde au démarrage suivant ; une base restaurée
depuis une version plus ancienne du schéma est remise à niveau par ses migrations.

### La base depuis infra-vps (restic)

Commandes du runbook infra-vps (`sauvegardes/README.md`, « Restaurer ») avec
`--tag base=pvzf` et `--path /pvzf.dump`, dépôt de l'hôte et `RESTIC_PASSWORD`
d'infra-vps ; puis le même `pg_restore` que ci-dessus.

### Un dump pré-migration

`.deploy/backups/pre-deploy-<horodatage>.dump.age` sur l'hôte : à copier sur le
poste d'administration, `age -d -i identite.txt`, puis le même `pg_restore`.

Détruire `identite.txt` et les fichiers en clair une fois fini (`shred -u`).

## Mise en service (ordre)

1. **Coffre** : les quatre variables requises sont dans `.env.prod` ; reporter dans
   le secret GitHub `ENV_PROD` (`coffre deployer PVZ-Modding-Tutorial-Web`, puis
   `scripts/setup-secrets.sh`). Sans elles, la livraison prod échoue (`:?`).
2. **Livrer la prod** : `migrate` crée `backup_run` et le rôle ; l'API envoie ses
   premières archives à 3 h UTC (ou tout de suite par l'onglet).
3. **infra-vps, en une fois** (son runbook, « Ajouter … à des sauvegardes déjà
   actives ») : `SAUVEGARDE_PVZF_HOTE=pvzf-modding-prod-postgres`,
   `SAUVEGARDE_PVZF_BASE=<POSTGRES_DB>`,
   `SAUVEGARDE_PVZF_UTILISATEUR=pvzf_modding_sauvegarde`,
   `SAUVEGARDE_PVZF_MOT_DE_PASSE=<BACKUP_ROLE_PASSWORD>` ; `pvzf` dans
   `SAUVEGARDE_BASES` et `SAUVEGARDE_JOURNAL_PAR_BASE` ; dans le code, `pvzf` dans
   `BASES_ATTENDUES` (`scripts/commun.sh`) et `'pvzf': 18` dans
   `BASES_D_APPLICATIONS` (`scripts/validate.sh`).
4. `verify.sh` d'infra-vps doit dire que la base `pvzf` répond au rôle et que son
   journal s'écrit ; l'onglet affiche alors la source « infra-vps ».

## Exploitation

- **Clé API** : la renouveler avant décembre 2027 (Scaleway, application
  `pvzf-sauvegardes-app`), mettre à jour le coffre, `ENV_PROD`, livrer, supprimer
  l'ancienne. L'onglet affiche « Bucket injoignable » si la clé est refusée.
- **Mot de passe du rôle** : `coffre generer PVZ-Modding-Tutorial-Web .env.prod
  BACKUP_ROLE_PASSWORD`, livrer, reporter côté infra-vps.
- **Test de restauration** des archives de l'application : au moins une fois par
  trimestre, la procédure ci-dessus dans un Postgres 18 jetable.
