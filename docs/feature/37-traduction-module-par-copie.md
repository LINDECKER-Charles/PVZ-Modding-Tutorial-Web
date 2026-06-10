# 37 · Tutoriel — traduction d'un module par copie liée (à la création)

> Phase 1 — Feature · Dépend de : [06 Multilingue](./06-tutoriels-multilingues.md), [14 Export/Import JSON](./14-export-import-module-json.md), [28 Détail module](./28-page-detail-module.md) · **Remplace** : [PP-T3](./PP-T3-traduction-mini-cours.md) (et l'ancien système de liaison de versions) · Débloque : —

## Objectif

Remplacer le système de traduction actuel — impraticable et non fonctionnel — par un mécanisme **simple et ergonomique** : à la **création d'un module**, l'utilisateur peut indiquer que ce module est la **traduction d'un module existant**. Il choisit la source dans un **sélecteur (modal)**, tout le contenu est **copié**, et il obtient un module complet dans la langue d'origine qu'il n'a plus qu'à **traduire sur place** (plus aucun copier-coller d'une fenêtre à l'autre). Le module traduit est **automatiquement en brouillon** et reste **lié** à sa source.

## Pourquoi ce changement

- L'ancien panneau de traduction (lier des versions, créer une traduction, **saisir un slug**) est compliqué, oblige à des allers-retours d'édition et **ne fonctionne pas**.
- L'approche par mini-cours ([PP-T3](./PP-T3-traduction-mini-cours.md), déjà partiellement en base) complexifie le modèle (module multi-langues). On revient à un modèle **mono-langue par module**, plus lisible.
- Copier tout le module dès la création donne au traducteur le cours entier à adapter, en une fois.

## Comportement cible (UX)

1. Formulaire de création de module : case à cocher **« Ce module est la traduction d'un module existant »**.
2. Si cochée → un **modal** s'ouvre et liste les modules **candidats** (recherche par titre, exclure les modules déjà dans une autre langue du même groupe). **Pas de saisie de slug.**
3. À la validation : le contenu de la source est **copié** dans un **nouveau module** :
   - **Statut forcé = Brouillon** (Draft), car non prêt.
   - **Langue = la langue choisie** pour la traduction.
   - **Lien de traduction** conservé (voir contrainte ci-dessous).
4. Redirection vers l'**édition** du nouveau module : tout le contenu est là, dans la langue source, prêt à être traduit manuellement.

## Contrainte d'intégrité (essentielle)

Un **groupe de traduction** (`TranslationGroupId`) ne peut contenir **qu'un seul module par langue**. Impossible d'avoir, p. ex., 4 modules anglais « traduction » d'un même module français. À la création d'une traduction :
- si la source n'a pas de `TranslationGroupId`, en créer un et l'assigner **à la source ET à la copie** ;
- si une traduction existe déjà dans la **langue cible** pour ce groupe → **refus** (`ProblemDetails` clair, message i18n).

## État existant (à réutiliser / réconcilier)

- `Module.TranslationGroupId` (Guid?) **existe déjà** ; `ContentStatus.Draft` existe.
- `ModuleTransferService` (feature 14) sait déjà **copier** un module complet (leçons + `ContentBlocks` + médias, régénération des dérivés WebP) lors de l'import → **factoriser** cette logique de clonage.
- **Réconciliation [PP-T3]** : `Lesson.Language` a été ajouté et `Module.Language` est devenu « défaut », le module agrégeant `DISTINCT(lessons.Language)`. Avec le modèle mono-langue, **revenir à `Module.Language` comme langue autoritative** et **synchroniser toutes les leçons** d'un module sur cette langue (à la copie comme à l'édition). Le mécanisme « Traduire un mini-cours » de PP-T3 est **supprimé**.

## Étapes d'implémentation

### Back
1. **Service de clonage** : extraire de `ModuleTransferService` (ou nouveau `ModuleCloneService`) une méthode interne `CloneModule(sourceId, targetLanguage, actorId)` qui :
   - crée le module (slug régénéré, `Status = Draft`, `Language = targetLanguage`, `AuthorId = actor`),
   - copie les leçons (slugs régénérés, `Language = targetLanguage`, `Status = Draft`) et leurs `ContentBlocks` ordonnés,
   - **copie les fichiers médias** référencés (indépendance des modules : supprimer une version ne casse pas l'autre) + régénère les dérivés WebP, en réécrivant les URLs,
   - gère le `TranslationGroupId` (création/réutilisation) et la **contrainte d'unicité de langue**.
2. **Endpoint** : `POST /api/modules/translate { sourceModuleId, targetLanguage }` (réservé MODDER+/auteur, `RateLimit`). Retourne le module créé (slug) pour redirection. Erreurs en `ProblemDetails` (source introuvable, langue déjà présente dans le groupe, langue cible = langue source).
3. **DTO module** : exposer le groupe de traduction et les langues disponibles (liste des modules liés + leur langue) pour l'affichage du lien entre versions.
4. **Nettoyer l'ancien système** : retirer/neutraliser les endpoints `createTranslation`/`linkTranslation` par slug et la liaison manuelle de versions.

### Back — réconciliation PP-T3 / export
5. Repasser `Module.Language` en langue **autoritative** ; à chaque écriture de leçon, forcer `Lesson.Language = Module.Language` (garder la colonne pour compat, mais synchronisée).
6. **Export/import (feature 14)** : la langue redevient portée par le module ; conserver la rétro-compat des archives 1.x/2.x (lire `LessonNode.Language` si présent, sinon `Module.Language`). Documenter le `SchemaVersion`.

### Front
7. **module-editor (création)** : case « traduction d'un module existant » + **modal de sélection** (recherche par titre, exclusion des langues déjà prises dans le groupe). Supprimer l'ancien panneau de traduction (liaison par slug, versions liées).
8. Après création de la traduction : rediriger vers l'édition du nouveau module (cf. [PP-T2](./PP-T2-redirect-creation-module.md)).
9. **module-detail** : afficher les **versions traduites liées** (drapeaux/langues) avec navigation entre elles.

## Points d'attention

- **Médias** : copier les fichiers (ne pas partager les mêmes URLs entre deux modules) pour éviter les suppressions en cascade ; aligner avec [PP2-I1](./PP2-I1-upload-suppression-format-brut.md) (pas de format brut conservé) lors de la régénération.
- **Slugs** : toujours régénérés côté serveur ; jamais saisis par l'utilisateur (cf. [FIX-5](./FIX-backlog.md)).
- **Statut** : Draft forcé, non contournable côté API.
- **Migration** : si des modules multi-langues ont été créés via PP-T3, prévoir une normalisation (un module = une langue) ou la documenter.
- **i18n / a11y** : modal accessible (focus piégé, échap), libellés traduits, drapeaux avec alternative texte. **Aucun émoji.**
- `graphify update .` + tests (clonage, unicité de langue, Draft forcé, copie des médias, rétro-compat import).

## Critères d'acceptation

- À la création, cocher « traduction d'un module existant » ouvre un sélecteur de module (pas de slug) ; valider copie **tout** le contenu dans un nouveau module **en brouillon**, **lié** à la source.
- Impossible de créer deux traductions de **même langue** dans un groupe (message clair).
- Le traducteur édite la copie sur place (contenu complet présent), sans copier-coller externe.
- L'ancien système de liaison de versions est retiré ; `module-detail` montre les versions liées.
- Médias copiés et indépendants ; export/import cohérent ; tests verts.
