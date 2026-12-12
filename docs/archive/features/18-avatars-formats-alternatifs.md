# 18 · Formats alternatifs pour les avatars utilisateurs

> Phase 1 — Feature · Dépend de : [02 Sharp + formats alternatifs](./02-sharp-formats-alternatifs-seo.md) · Débloque : —

## Objectif

Appliquer la génération de **formats alternatifs optimisés** (WebP/AVIF + tailles) aux **avatars / photos de profil**, comme pour les images de forum et de tutoriel.

## État existant

- `IUserUploadService` / `UserUploadService` : upload des photos de profil déjà en place (`uploads/profile-pictures/`, ex. `1_pdp.png`).
- `User.PdpPath` : chemin de l'avatar (défaut `public/assets/placeholder.png`).
- `ImageProcessingService` introduit en feature 02 (le service de conversion existe).

## Dépendances

- **Amont** : feature 02 (réutilise le pipeline Sharp).
- **Aval** : feature 09 (SEO) — un avatar optimisé sert aussi de `og:image` sur les profils publics.

## Étapes principales

### Backend
1. Brancher `ImageProcessingService` dans `UserUploadService` après l'écriture de l'avatar : générer `.webp`/`.avif` + tailles d'affichage utiles (ex. 32, 64, 128, 256).
2. Mettre à jour `User.PdpPath` (ou une structure de variantes) pour exposer les dérivés.
3. Regénérer/migrer les avatars existants (script ponctuel) ou générer à la volée au premier accès.
4. Nettoyer les anciens dérivés au changement d'avatar.

### Frontend
1. Afficher l'avatar via `<picture>` avec `srcset` selon le contexte (header, commentaires, profil).
2. Fallback placeholder si l'avatar n'existe pas.

## Fichiers impactés

- `back/Infrastructure/Services/External/Upload/UserUploadService.cs`
- `back/Domain/Entities/Users/User.cs` (si structure de variantes)
- `back/Migrations/` (si changement de schéma) + script de regénération
- `front/src/app/components/shared/` (composant avatar)

## Points d'attention

- **Tailles ciblées** : les avatars sont petits et fréquents → privilégier quelques tailles fixes et un format moderne, pas un `srcset` géant.
- **Cohérence** : même config/service que la feature 02 (ne pas dupliquer la logique Sharp).
- **Existant** : prévoir la migration des avatars déjà uploadés.
- **Cache** : noms versionnés pour invalider le cache au changement d'avatar.

## Critères d'acceptation

- Un nouvel avatar génère ses variantes WebP/AVIF.
- Les avatars sont servis en format moderne avec fallback.
- Les avatars existants sont migrés (ou générés à la volée).
