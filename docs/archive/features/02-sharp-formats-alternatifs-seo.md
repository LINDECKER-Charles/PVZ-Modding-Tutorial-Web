# 02 · Sharp auto + formats alternatifs + description SEO

> Phase 1 — Feature · Dépend de : [01 Upload images](./01-upload-images-forum-tuto.md) · Débloque : [08 Sharp assets statiques](./08-preprod-sharp-assets-statiques.md), [09 SEO](./09-preprod-seo.md)

## Objectif

À chaque upload d'image (forum ou tuto), générer automatiquement des **formats alternatifs optimisés** (WebP/AVIF + variantes de taille) pour le SEO et la perf, et **demander à l'utilisateur une description (texte alternatif)** au moment de l'upload pour les questions et les tutoriels.

## État existant

- Pipeline d'upload de la feature 01 (`FileUploadService` + services par usage).
- `ContentBlock.ImagesJson` stocke déjà `{ url, caption, alt }` → l'`alt` y est prévu.
- **Pas encore** de SixLabors.ImageSharp dans `Program.cs` (à ajouter).

## Dépendances

- **Amont** : feature 01 (point d'écriture des fichiers).
- **Aval** : feature 08 réutilise le service Sharp ; feature 09 (SEO) consomme `alt` + `og:image`.

## Étapes principales

### Backend
1. Ajouter le package **SixLabors.ImageSharp** (NuGet) — licence à vérifier (commercial ≥ certains seuils).
2. Créer `IImageProcessingService` / `ImageProcessingService` :
   - À partir de l'original, générer : `.webp` + `.avif` (qualité paramétrable) et, optionnellement, plusieurs largeurs (`srcset` : ex. 480/960/1440).
   - Conserver l'original (ou une version recompressée) comme fallback.
   - Nommage déterministe : `{guid}.{w}.{ext}` pour reconstruire le `srcset`.
3. Brancher ce service **après** l'écriture du fichier dans les services d'upload (forum + tuto).
4. Stocker dans `ImagesJson` (ou table dédiée) la liste des variantes : `{ src, srcset, alt, width, height }`.
5. Rendre l'`alt`/description **obligatoire** côté DTO pour les images de question et de tutoriel.

### Frontend
1. À l'upload, ouvrir une **modale demandant la description (alt)** — bloquante pour question/tuto, le champ ne peut pas être vide.
2. Rendu via `<picture>` : `<source type="image/avif">`, `<source type="image/webp">`, `<img srcset ... loading="lazy" alt="...">`.
3. Helper de génération de balise `<picture>` réutilisable.

## Fichiers impactés

- `back/back-pvzf-modding.csproj` (package ImageSharp)
- `back/Program.cs` (enregistrement du service)
- `back/Infrastructure/Services/External/Upload/` (nouveau `ImageProcessingService`, hook dans les uploads)
- `back/API Layer/Dtos/` (alt obligatoire, variantes)
- `front/src/app/components/shared/` (modale description + composant `<picture>`)

## Points d'attention

- **Performance** : la conversion AVIF est coûteuse CPU → la faire en arrière-plan (queue/`BackgroundService`) si l'upload doit rester rapide, ou accepter une latence à l'upload.
- **Idempotence** : ne pas regénérer les variantes si elles existent déjà.
- **Stockage** : prévoir l'espace disque (plusieurs dérivés par image) et le nettoyage des dérivés à la suppression.
- **a11y + SEO** : `alt` obligatoire = double bénéfice accessibilité (feature 12) et SEO (feature 09).
- **Licence ImageSharp** : valider la conformité licence pour un usage en prod.

## Critères d'acceptation

- Après upload, WebP et AVIF sont générés et servis via `<picture>`.
- Impossible de publier une question/un tuto avec une image sans description.
- Lighthouse (feature 12) ne signale plus « images au format nouvelle génération » ni « images sans alt ».
