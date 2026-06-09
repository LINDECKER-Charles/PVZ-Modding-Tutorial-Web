# 19 · Panneau admin — poids total de `wwwroot`

> Phase 1 — Feature · Dépend de : refacto terminé (admin existant) · Débloque : —

## Objectif

Ajouter dans l'admin un **panneau de stockage** indiquant le **poids total de `wwwroot`** et le **détail de ce qui pèse le plus** (par dossier / type de fichier), pour surveiller l'espace consommé par les uploads et assets.

## État existant

- `back/wwwroot/` : `public/` (assets) + `uploads/` (`profile-pictures/`, et bientôt `forum/`, `tutorial/`, `messages/`).
- Features 01/02/16/18 vont augmenter le volume d'uploads et de dérivés → besoin de visibilité.

## Dépendances

- **Amont** : refacto + admin.
- **Aval** : complémentaire de 17 (logs). Utile au profilage de la feature 13 (charge) et au dimensionnement.

## Étapes principales

### Backend
1. Service `IStorageStatsService` : parcourt `wwwroot` et agrège tailles par dossier (et par extension), nombre de fichiers, top N des plus gros éléments.
2. Endpoint `GET /api/admin/storage` (réservé `AdminPolicy`) → renvoie : total, répartition par dossier (`uploads/forum`, `uploads/tutorial`, `uploads/messages`, `uploads/profile-pictures`, `public`), top fichiers.
3. **Coût** : mettre en cache le résultat (calcul I/O potentiellement lourd) avec un TTL + un bouton « recalculer ».

### Frontend
1. Panneau admin « Stockage » : total formaté (Mo/Go), graphique de répartition (par dossier/type), tableau top N.
2. Bouton « rafraîchir » (déclenche le recalcul).

## Fichiers impactés

- `back/Infrastructure/Services/` (`StorageStatsService`)
- `back/API Layer/Controllers/Admin/`
- `front/src/app/components/admin/` (panneau stockage)

## Points d'attention

- **Performance** : un scan récursif complet peut être lourd → cache + TTL, calcul asynchrone, ne pas bloquer la requête.
- **Sécurité** : `AdminPolicy` uniquement ; ne pas exposer les chemins absolus du serveur.
- **Cohérence dérivés** : avec Sharp (02/18), chaque image a plusieurs variantes → le détail aide à repérer les dérivés orphelins (lien avec le nettoyage).
- **Évolutivité** : si stockage externalisé (S3/CDN) un jour, abstraire la source des stats.

## Critères d'acceptation

- Le panneau affiche le poids total de `wwwroot` et la répartition par dossier/type.
- Le top des plus gros éléments est listé.
- Le calcul est mis en cache et rafraîchissable, réservé aux admins.
