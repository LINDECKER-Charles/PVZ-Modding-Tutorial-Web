# 17 · Bouton admin — téléchargement de tous les logs

> Phase 1 — Feature · Dépend de : refacto terminé (panneau admin existant) · Débloque : —

## Objectif

Ajouter dans le **panneau admin** un bouton permettant de **télécharger l'ensemble des logs** de l'application (fichiers de log applicatifs et/ou audit log) en un seul fichier.

## État existant

- Panneau admin + `AdminController` + `AdminAuditLogController` (journal d'audit déjà présent en base).
- Logs applicatifs : selon la configuration de logging .NET (fichiers, console). À localiser (`devops-pvzf-modding`, dossier de logs, ou provider configuré).

## Dépendances

- **Amont** : refacto + admin existant.
- **Aval** : complémentaire de la feature 19 (panneau poids `wwwroot`) et 05 (modération/audit).

## Étapes principales

### Backend
1. Identifier les sources : fichiers de log applicatifs (dossier de logs) + table d'audit (`AdminAuditLog`).
2. Endpoint `GET /api/admin/logs/download` (réservé `AdminPolicy`) :
   - archiver les fichiers de log (et/ou exporter l'audit en CSV/JSON) dans un `.zip` en flux,
   - filtre optionnel par plage de dates,
   - renvoyer en `application/zip` (streaming, pas tout en mémoire).
3. Sécuriser : `AdminPolicy`, `RateLimit`, et **journaliser le téléchargement** lui-même (qui a exporté les logs).

### Frontend
1. Bouton « Télécharger les logs » dans le panneau admin (avec sélecteur de période optionnel).
2. Indicateur de progression / téléchargement du fichier.

## Fichiers impactés

- `back/API Layer/Controllers/Admin/` (endpoint download)
- `back/Infrastructure/Services/` (collecte/archivage des logs)
- Configuration de logging (`Program.cs` / appsettings) si besoin de fixer un dossier de logs
- `front/src/app/components/admin/`

## Points d'attention

- **Sécurité / confidentialité** : les logs peuvent contenir des données sensibles → strictement `ADMIN`+, accès tracé. Éviter d'exposer secrets/tokens dans les logs (à vérifier).
- **Volume** : streamer le zip, borner la plage de dates, éviter l'OOM sur de gros logs.
- **Rotation** : tenir compte d'une éventuelle rotation/compression existante des fichiers.
- **RGPD** : un export de logs = données personnelles potentielles, cohérent avec la politique de confidentialité (feature 07).

## Critères d'acceptation

- Un admin télécharge une archive contenant les logs (et/ou l'audit) sur la période choisie.
- L'endpoint est réservé aux admins et le téléchargement est journalisé.
- Le téléchargement fonctionne sur de gros volumes sans saturer la mémoire.
