# PP3-I1 · Upload — supprimer réellement le format brut + Sharp sur les avatars

> Lot FIX-PREPROD-3 · Domaine : Upload / Stockage · Type : back (+ front léger) · Priorité : moyenne · Re-fix de : [PP2-I1 suppression format brut](./PP2-I1-upload-suppression-format-brut.md), [18 Avatars formats alternatifs](./18-avatars-formats-alternatifs.md) · Recoupe : [02 Sharp + formats alternatifs](./02-sharp-formats-alternatifs-seo.md), [08 Sharp assets statiques](./08-preprod-sharp-assets-statiques.md), [19 Poids wwwroot](./19-admin-poids-wwwroot.md)

## Objectif

Deux symptômes constatés par le PO **après** que PP2-I1 (suppression du brut) et la feature 18 (avatars) aient été marqués faits, à corriger ensemble car ils partagent le même pipeline :

1. **Le format original n'est pas supprimé** après conversion. Un upload `x.png` produit bien `x.webp` (pleine taille) + variantes (`x.480.webp`, …) mais le `x.png` reste sur disque. Attendu : une fois les dérivés WebP générés avec succès, l'original brut disparaît (forum, tutoriel, MP **et** avatars).
2. **Les photos de profil ne reçoivent pas de formats alternatifs.** Attendu : appliquer le même pipeline Sharp (WebP pleine taille + variantes de tailles avatar) aux avatars, et que ces variantes soient réellement produites **et servies** (srcset).

## Constat technique (à confirmer par l'implémenteur)

Le pipeline est en grande partie déjà câblé ; le problème est qu'il n'aboutit pas en pratique. Trois causes plausibles, à investiguer dans l'ordre :

1. **Travail PP2-I1 non finalisé / non commité.** *(vérifié)* La suppression de l'original (`ImageProcessingService.TryDeleteRedundantOriginal`) **n'est pas dans `HEAD`** : `git show HEAD:…/ImageProcessingService.cs` ne contient pas la méthode, qui n'existe **que dans l'arbre de travail** (`git diff HEAD` → +52 lignes sur ce fichier ; `ImageProcessingService.cs` & co. en `M`). Selon le build réellement exécuté/déployé, la suppression peut donc tout simplement ne pas être active. **Première action : finaliser, tester puis committer ce travail en cours** (ne pas le réécrire de zéro).

2. **Échec silencieux de Sharp → repli qui explique les DEUX symptômes.** `GenerateDerivativesAsync` est résilient : en cas d'exception, il tombe dans le `catch` → `Fallback`, ce qui (a) **conserve l'original** (aucune suppression) et (b) **ne produit aucun dérivé** (srcset vide). Un échec de génération expliquerait donc à lui seul le PNG conservé **et** l'absence de formats alternatifs sur les avatars. → Vérifier la présence de `LogWarning("Échec de génération des dérivés WebP… ; repli sur l'original.")` dans les logs sur un upload réel (avatar et forum), et la cause (décodage, droits d'écriture sur le dossier, config ImageSharp).

3. **Suppression conditionnée au seul chemin de succès.** `TryDeleteRedundantOriginal` n'est appelée qu'après production réussie du WebP pleine taille, et **préserve volontairement** `.webp` (original = cible) et `.gif` (animation non convertie). Ce comportement est correct, mais il faut s'assurer qu'il couvre bien le cas avatar (extension d'origine `.png`/`.jpg`/`.jpeg`).

Côté avatars, **le pipeline est déjà câblé de bout en bout** (vérifié dans l'arbre de travail) :
- *Génération* — `UserUploadService.UpdatePdpAsync` appelle `GenerateDerivativesAsync(originalPath, AvatarWidths)` avec `AvatarWidths = { 32, 64, 128, 256 }`, stocke la pleine taille (`derivatives.PrimaryUrl`) dans `User.PdpPath`, renvoie les `VariantWidths` réellement produites, nettoie l'ancien avatar via `DeleteWithDerivativesAsync`.
- *Service des variantes* — l'avatar n'est pas servi en statique mais via l'endpoint blob par slug (`GET /api/user/public/{slug}/pdp?w=<n>`). `UserController.ResolveVariantPath` mappe `?w=` sur `<base>.<w>.webp` avec repli gracieux (largeur absente, original non-WebP, fichier de variante manquant).
- *Consommation front* — le composant partagé `app-avatar` **rend déjà** `<picture><source type="image/webp" srcset sizes>` quand son input `srcset` est activé (`srcsetValue` ⇐ `avatarSrcsetForSlug` ⇒ `…?w=32 32w, …`). Cet input vaut **`false` par défaut**.

Conséquence : si les formats n'apparaissent pas, ce n'est **pas** un défaut de support front, mais soit l'**échec Sharp** (cause 2 — aucune variante produite, srcset vide), soit le simple fait que **`[srcset]` n'est pas activé** aux points d'usage avatar.

## Étapes d'implémentation

### Backend
1. **Finaliser + committer** la suppression de l'original (PP2-I1) : valider que sur un upload réussi (`.png`/`.jpg`/`.jpeg`) l'original brut est bien supprimé une fois le WebP pleine taille présent, sur **tous** les points d'entrée — forum (`ForumMediaUploadService`), tutoriel (`TutorialMediaUploadService`), MP (messagerie), **avatars** (`UserUploadService`).
2. **Diagnostiquer l'échec Sharp** s'il existe (cause 2) : reproduire un upload, lire les logs, corriger la cause racine pour que les dérivés soient réellement produits (sinon la suppression ne se déclenche jamais et les avatars n'ont pas de variantes).
3. **Avatars** : confirmer que `GenerateDerivativesAsync(…, AvatarWidths)` produit bien `{userId}_pdp.webp` + variantes (32/64/128/256) et que l'original `{userId}_pdp.<ext>` est supprimé après succès. Vérifier le nettoyage des anciens dérivés au changement d'avatar.
4. **Résilience préservée** : si la conversion échoue, garder l'original et continuer à le servir (jamais d'image cassée) — mais l'échec doit alors être visible (log + remontée), pas silencieux.
5. **Cas préservés explicitement** : original déjà `.webp` (ne pas supprimer la pleine taille servie) ; `.gif` animé (conserver l'original tant qu'on n'encode pas de WebP animé).

### Frontend (avatars)
6. **Ne pas recréer le support srcset** : `app-avatar` le porte déjà. Le reste-à-faire est d'**activer `[srcset]="true"`** sur les `app-avatar` aux points d'usage (header/nav, cards forum, profil public, auteurs tutoriel) **une fois les variantes confirmées générées** (sinon `srcsetValue` reste inopérant et le rendu retombe sur `src` simple — sans régression). Vérifier que chaque usage passe bien le `slug`. Le fallback placeholder (initiale) existe déjà dans le composant ; ne pas le dupliquer.

## Points d'attention

- **Idempotence** : la génération peut être rejouée (ex. import de module) → gérer l'absence de l'original sans erreur « fichier introuvable » ; ne pas resupprimer/regénérer en boucle.
- **Best-effort non bloquant** : un échec de suppression de l'original ne doit pas faire échouer l'upload (log + maintenance), mais un échec de **génération** doit être traité (cause 2), pas masqué.
- **Rétroactif (optionnel)** : prévoir une commande de maintenance pour purger les `.png`/`.jpg` bruts déjà présents sur disque et regénérer les variantes d'avatars existants (gain de place, cf. [19](./19-admin-poids-wwwroot.md)).
- **Tests** : couvrir le chemin de suppression (original supprimé après succès) et le chemin de repli (original conservé si Sharp échoue), pour avatar et média forum.

## Critères d'acceptation

- Après un upload réussi (forum, tutoriel, MP, **avatar**), l'original brut (`.png`/`.jpg`/`.jpeg`) n'est plus présent sur disque ; seuls les WebP (pleine taille + variantes) subsistent.
- Un nouvel avatar génère ses variantes WebP (32/64/128/256) **et** elles sont servies via `srcset` ; fallback placeholder si absence.
- En cas d'échec de conversion, l'original est conservé et servi (aucune image cassée), et l'échec est tracé (log), pas silencieux.
- Les cas `.webp` (déjà cible) et `.gif` (animation) sont préservés explicitement.
- Le travail PP2-I1 en cours est commité (plus de divergence entre `HEAD` et l'arbre de travail sur ce pipeline).
- Tests unitaires ajoutés (suppression vs repli) ; couverture maintenue ≥ 85%.
