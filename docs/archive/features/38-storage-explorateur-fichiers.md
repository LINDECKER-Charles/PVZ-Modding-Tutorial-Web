# 38 · Admin — explorateur de fichiers `wwwroot`

> Phase 1 — Feature · Dépend de : [19 Admin poids wwwroot](./19-admin-poids-wwwroot.md), [35 Backend analytics admin](./35-refonte-admin-backend-analytics.md) (contexte admin), FIX-4 (visualisation images) · Débloque : —

## Objectif

Ajouter, dans le panneau **Stockage** de l'admin, un **explorateur de fichiers** de l'arborescence `wwwroot` permettant de **parcourir, consulter et télécharger n'importe quel fichier** (pas seulement les images).

## État existant

- `AdminStorageController` + `StorageStatsService` : stats agrégées (total, par dossier, par type, plus gros fichiers) — [feature 19](./19-admin-poids-wwwroot.md).
- FIX-4 : visualisation des **images** d'un dossier (grille de miniatures).
- Manque : une **navigation libre** dans l'arborescence avec consultation/téléchargement de tout type de fichier.

## Comportement cible

- Vue arborescente / par dossier : lister dossiers et fichiers d'un répertoire de `wwwroot`, naviguer (entrer dans un dossier, remonter), avec taille et date.
- Pour chaque fichier : **consulter** (aperçu inline si supporté : image, texte/jsonl, …) et **télécharger**.
- Tri (nom / taille / date) et fil d'Ariane du chemin courant.

## Étapes d'implémentation

### Back
1. **Listing** : `GET /api/admin/storage/browse?path=<relatif>` (policy admin) → contenu d'un répertoire : sous-dossiers + fichiers `{ name, relativePath, isDir, bytes, lastModifiedUtc, ext }`, trié. Pagination si dossier volumineux.
2. **Téléchargement** : `GET /api/admin/storage/file?path=<relatif>` (policy admin) → flux du fichier en `Content-Disposition: attachment` (ou `inline` pour aperçu), type MIME correct, **streaming**.
3. **Sécurité (critique)** :
   - **Anti path-traversal** : normaliser le chemin et **vérifier qu'il reste sous `wwwroot`** (rejeter `..`, chemins absolus, liens). Refus net (`ProblemDetails` 400/403) sinon.
   - Réservé `ADMIN`+, `RateLimit`, et **journaliser** chaque consultation/téléchargement dans l'audit (qui a accédé à quel fichier — cohérent RGPD / [17](./17-admin-telechargement-logs.md)).
   - Borne de taille pour l'aperçu inline (texte) ; au-delà → téléchargement seulement.
4. Réutiliser la base de chemin de `StorageStatsService` (racine `wwwroot`, dossiers `uploads`/`public`).

### Front
1. Dans `components/admin/storage-stats/` (ou nouveau sous-composant `storage-explorer`) : navigateur de dossiers (fil d'Ariane, entrer/remonter), table fichiers (nom, taille, date, actions **Consulter** / **Télécharger**).
2. Aperçu : images en miniature/plein format (réutiliser la grille FIX-4), fichiers texte/jsonl en panneau, autres → téléchargement direct.
3. Brancher sur les endpoints `browse` / `file`. États vide/erreur/chargement via [24](./24-design-system-composants-partages.md). **Aucun émoji** (SVG/sprites), i18n, a11y (navigation clavier, libellés).

## Points d'attention

- **Path-traversal** : c'est le point de sécurité n°1 — tester `..%2f`, chemins encodés, séparateurs Windows/Unix.
- **Données sensibles** : `wwwroot` peut contenir des uploads utilisateurs et des logs → accès strictement admin, **tracé**.
- **Volume** : streaming + pagination ; ne pas charger un gros fichier en mémoire.
- **Cohérence** : aligner avec le bouton « Recalculer » et les stats existantes ; ne pas dupliquer la logique de parcours.

## Critères d'acceptation

- Un admin parcourt l'arborescence `wwwroot`, consulte et télécharge n'importe quel fichier.
- Toute tentative de sortir de `wwwroot` est rejetée (anti path-traversal vérifié par tests).
- Accès réservé aux admins et chaque accès est journalisé.
- Téléchargement en streaming (pas d'OOM sur gros fichiers) ; UI sans émoji, traduite, accessible.
