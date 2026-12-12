# 14 · Export / Import d'un module au format JSON

> Phase 1 — Feature · Dépend de : [01 Upload images](./01-upload-images-forum-tuto.md), [06 Tutoriels multilingues](./06-tutoriels-multilingues.md) · Débloque : —

## Objectif

Permettre d'**exporter un module complet au format JSON** (avec ses leçons, blocs de contenu et métadonnées) puis de le **réimporter** sur une autre instance. Cas d'usage principal : **préparer/valider un module en dev**, puis l'exporter et l'importer en **prod** sans ressaisie.

## État existant

- Modèle de contenu complet : `Module` → `Lesson` → `ContentBlock` (markdown, code, vidéo, image/gallery via `ImagesJson`, compare), + `LessonVersion` (snapshots), `Module.Language`, `Module.TranslationGroupId`.
- Services applicatifs Tutorial + `LessonController` (déjà capables de lire la structure d'un module).
- Upload des médias (feature 01) → les blocs image référencent des fichiers sous `uploads/...`.

## Dépendances

- **Amont** :
  - **01 (upload images)** : un module contient des images uploadées → l'export/import doit gérer ces médias.
  - **06 (multilingue)** : décider si l'export porte sur **un module** (une langue) ou sur **tout un `TranslationGroupId`** (toutes les versions traduites).
- **Aval** : aucune feature ne dépend de celle-ci. Concerne les tests (11) et le SEO indirectement (contenu importé indexable).

## Étapes principales

### Backend
1. **Schéma d'échange versionné** : définir un DTO `ModuleExport` (avec `schemaVersion`) sérialisé en JSON :
   - module (slug, titre, summary, ordre, statut, langue, `translationGroupId`),
   - leçons ordonnées (slug, titre, summary, difficulté, statut, ordre, `translationGroupId`),
   - blocs de contenu ordonnés (type + champs spécifiques, `ImagesJson` inclus),
   - métadonnées d'export (date, version applicative, instance source).
2. **Export** : `GET /api/modules/{id}/export` (ou `/api/admin/...`) → renvoie le JSON (téléchargement). Option `?withTranslations=true` pour exporter tout le `TranslationGroupId`.
3. **Gestion des médias** (point clé) :
   - **Option A (recommandée)** : export en **archive** (`.zip`) contenant `module.json` + les fichiers médias référencés ; à l'import, les médias sont réécrits dans `uploads/` et les URLs réécrites.
   - **Option B (simple)** : export JSON seul avec URLs absolues ; l'import suppose les médias déjà accessibles (CDN/URL publique). Moins robuste pour dev→prod.
4. **Import** : `POST /api/modules/import` (multipart : JSON ou zip) :
   - valider le `schemaVersion` et le schéma,
   - mode **création** (nouveaux IDs, slugs vérifiés/uniques) ou **mise à jour** (upsert par slug/`translationGroupId`),
   - réimporter les médias et réécrire les URLs (option A),
   - import **transactionnel** (tout ou rien),
   - renvoyer un **rapport d'import** (créé/mis à jour/ignoré, conflits, médias).
5. **Sécurité / rôles** : réservé à `ModderPolicy`/`AdminPolicy` (création de contenu). `RateLimit` sur l'import.

### Frontend
1. Bouton **« Exporter »** sur la page d'admin/édition d'un module (télécharge le `.json`/`.zip`), avec option « inclure les traductions ».
2. Écran **« Importer un module »** : upload du fichier, **prévisualisation** (titre, nb leçons, langue, médias détectés), choix création vs mise à jour, puis confirmation.
3. Affichage du **rapport d'import** et gestion des conflits de slug.

## Fichiers impactés

- `back/API Layer/Dtos/Tutorial/` (DTO `ModuleExport` versionné)
- `back/API Layer/Controllers/Tutorial/` (ou `Admin/`) — endpoints export/import
- `back/Infrastructure/Services/Application/Tutorial/` — service export/import (+ réécriture médias)
- `back/Infrastructure/Services/External/Upload/` — réimport des médias (réutilise `FileUploadService`)
- `front/src/app/components/tutorial/` ou `.../admin/` — boutons export + écran import
- `front/src/app/services/request/tutorial/`

## Points d'attention

- **IDs vs slugs** : ne jamais transporter les IDs auto-incrémentés comme identité ; identifier par **slug** (+ `translationGroupId`) et regénérer les IDs à l'import. Préserver l'ordre des leçons/blocs.
- **Médias** : c'est le piège principal du dev→prod. Sans bundling (option A), les images uploadées en dev seront cassées en prod. Réécrire systématiquement les URLs.
- **Conflits de slug** : stratégie explicite (refus, suffixe, ou mise à jour). Slugs uniques garantis en base.
- **Versionnement du schéma** : `schemaVersion` obligatoire → l'import refuse proprement un schéma incompatible (et permet des migrations futures).
- **i18n / TranslationGroupId** : à l'import, recréer le lien de groupe de traduction de façon cohérente (nouveau Guid mappé, pas l'ancien copié à l'aveugle s'il existe déjà).
- **Sécurité de désérialisation** : valider strictement le JSON entrant (taille, types, enum de blocs, longueurs `MaxLength`), ne pas faire confiance au fichier importé.
- **Idempotence** : réimporter deux fois le même fichier ne doit pas dupliquer le module.
- **Transaction** : import atomique, rollback complet en cas d'échec partiel.

## Critères d'acceptation

- Export d'un module produit un fichier JSON (ou zip) complet et relisible.
- Import sur une instance vierge recrée le module, ses leçons, ses blocs **et ses images** dans le bon ordre.
- Un `schemaVersion` incompatible est rejeté avec un message clair.
- Les conflits de slug sont gérés selon la stratégie choisie ; aucun doublon en cas de double import.
- L'import est transactionnel (échec = aucun changement) et renvoie un rapport.
- Endpoints réservés aux rôles autorisés (`MODDER`+).
