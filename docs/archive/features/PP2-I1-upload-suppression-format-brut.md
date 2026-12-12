# PP2-I1 · Upload — ne pas conserver le format brut après conversion

> Lot FIX-PREPROD-2 · Domaine : Upload / Stockage · Type : back · Priorité : moyenne · Recoupe : [02 Sharp + formats alternatifs](./02-sharp-formats-alternatifs-seo.md), [08 Sharp assets statiques](./08-preprod-sharp-assets-statiques.md), [18 Avatars](./18-avatars-formats-alternatifs.md), [19 Poids wwwroot](./19-admin-poids-wwwroot.md)

## Objectif

Cesser de **conserver le fichier original brut** après génération des dérivés WebP. Aujourd'hui un upload `x.png` produit `x.webp` (pleine taille) + `x-250.webp`, `x-750.webp`, … **mais garde aussi `x.png`**, qui n'est plus servi et occupe de l'espace pour rien.

## État existant (analyse)

- Pipeline : `FileUploadService.UploadAsync` écrit l'**original**, puis `ImageProcessingService.GenerateDerivativesAsync(originalPath)` produit `<guid>.webp` (pleine taille) + `<guid>.<w>.webp`.
- L'**URL primaire servie est déjà le WebP pleine taille** (`ForumMediaUploadService`, messagerie, avatars) — l'original n'est donc plus référencé après génération.
- La **suppression** gère déjà « original + dérivés » (`FileUploadService` lignes ~153-159 : `<guid>.*.webp` + `<guid>.webp` ; `CommentService`/`TopicService`/`LessonService` : « supprime l'original ET ses dérivés »).

→ Il « suffit » de **supprimer l'original** une fois les dérivés générés avec succès, et de s'assurer que **plus rien ne le référence**.

## Étapes d'implémentation (back)

1. Dans le flux post-upload (après `GenerateDerivativesAsync` **réussi**) : **supprimer le fichier original** (`<guid>.<extension d'origine>`) dès lors qu'un **WebP pleine taille** existe.
2. **Résilience** : si la génération des dérivés **échoue** (repli actuel sur l'original), **conserver l'original** et continuer à le servir — ne jamais se retrouver sans aucune image.
3. **Référence stockée** : garantir que l'entité (média forum, bloc de leçon, avatar, image MP) pointe sur le **WebP pleine taille**, jamais sur l'original supprimé.
4. **Suppression / nettoyage** : vérifier que la logique de delete fonctionne quand l'original n'existe plus (suppression idempotente des dérivés par `<guid>`), sans erreur « fichier introuvable ».
5. **Couvrir tous les points d'entrée** : forum (`ForumMediaUploadService`), messagerie (`MessagingService`), avatars (feature 18), import de module (`ModuleTransferService`, régénération), et assets statiques si concernés (feature 08).

## Points d'attention

- **GIF animé** : la conversion WebP peut ne pas préserver l'animation selon la config Sharp → si l'équivalent animé n'est pas garanti, **conserver l'original** pour ce cas (ou produire un WebP animé). À décider/tester.
- **Original déjà WebP** : pas de doublon à supprimer (l'upload EST le format cible) ; éviter de supprimer la pleine taille.
- **Idempotence** : la génération peut être rejouée (import) → ne pas resupprimer/regénérer en boucle ; gérer l'absence d'original.
- **Rétroactif (optionnel)** : prévoir une commande/maintenance pour purger les originaux déjà présents en base (gain de place immédiat, cf. [19](./19-admin-poids-wwwroot.md)) — à confirmer.
- Best-effort non bloquant : un échec de suppression de l'original ne doit pas faire échouer l'upload (log + retry/maintenance).

## Critères d'acceptation

- Après un upload réussi, l'original brut n'est plus présent sur disque ; seuls les WebP (pleine taille + variantes) subsistent.
- En cas d'échec de conversion, l'original est conservé et servi (aucune image cassée).
- Aucune référence ne pointe vers un original supprimé ; suppression/nettoyage sans erreur.
- Tous les points d'entrée d'upload sont couverts ; cas GIF animé traité explicitement.
