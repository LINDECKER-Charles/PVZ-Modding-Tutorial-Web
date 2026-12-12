# PP-T3 · Tutoriel — modèle de traduction porté par le mini-cours

> ⚠️ **OBSOLÈTE — remplacée par la [feature 37 · Traduction de module par copie liée](./37-traduction-module-par-copie.md).**
> Après revue, le PO a choisi un modèle **mono-langue par module** : une traduction = une **copie liée** d'un module existant, créée en brouillon (voir feature 37). L'approche « langue portée par le mini-cours » décrite ci-dessous (partiellement implémentée : `Lesson.Language`, export 2.0) n'est **plus retenue** ; la feature 37 décrit la réconciliation. Document conservé pour historique.

> Lot FIX-PREPROD · Domaine : Tutoriel · Type : back+front (évolution DB) · Priorité : haute · Dépend de : — · Recoupe : [06 Multilingue](./06-tutoriels-multilingues.md), [14 Export/Import JSON](./14-export-import-module-json.md), [29 Éditeur de leçon](./29-refonte-editeur-lecon.md)

## Objectif

Inverser le modèle de traduction : la langue n'est plus définie au niveau **module** mais au niveau **mini-cours (leçon)**. Le module **agrège** les langues de ses mini-cours, et chaque mini-cours reçoit un bouton **« Traduire »** qui le **duplique** dans une autre langue (le moddeur n'a plus qu'à adapter le contenu). Plus clean et plus évolutif.

## État existant (analyse)

- `Module.Language` (`Domain/Entities/Tutorial/Module.cs`) est **requis** ; le commentaire indique « Les mini-cours en héritent ».
- `Lesson` (`Domain/Entities/Tutorial/Lesson.cs`) **n'a pas** de champ `Language` mais possède **déjà** `TranslationGroupId` (Guid?), tout comme `Module`.
- L'export/import (`ModuleExportRecords.cs`, feature 14) porte `Language` sur `ModuleNode` ; `LessonNode` a déjà un `TranslationKey` mais **pas** de `Language`.

→ L'inversion est donc en partie pré-câblée (groupe de traduction déjà au niveau leçon).

## Modèle cible

- **`Lesson.Language`** (nouveau, `required`, `MaxLength(10)`) : la langue du mini-cours.
- **`Lesson.TranslationGroupId`** (existant) : relie les versions traduites **d'un même mini-cours**.
- **`Module`** : ne porte plus la langue comme source de vérité du contenu. Les langues du module = `DISTINCT(lessons.Language)`. (Choix à acter : soit **supprimer** `Module.Language`, soit le conserver comme « langue principale/par défaut » non contraignante. Recommandé : le conserver comme défaut de pré-remplissage à la création d'un mini-cours, sans l'utiliser pour le filtrage.)

## Étapes d'implémentation

### Back — schéma & migration
1. Ajouter `Language` à `Lesson` (entité + config EF).
2. **Migration EF** `AddLessonLanguage` :
   - `AddColumn Lesson.Language` (string, len 10, nullable temporairement).
   - **Data migration** : `UPDATE Lesson SET Language = (SELECT Module.Language FROM Module WHERE Module.Id = Lesson.ModuleId)`.
   - Passer la colonne en `NOT NULL` après backfill.
3. Décider du sort de `Module.Language` (garder comme défaut OU drop dans une 2ᵉ étape de migration une fois le front migré). Documenter le choix dans `docs/tutorial-system.md`.

### Back — services & API
4. Création/édition de mini-cours : accepter `language` ; défaut = `Module.Language` (si conservé) ou langue d'interface.
5. **Endpoint « Traduire un mini-cours »** : `POST /api/lessons/{id}/translations { targetLanguage }` →
   - Refuser si une version existe déjà dans ce groupe pour `targetLanguage` (400 `ProblemDetails` clair).
   - **Dupliquer** la leçon : nouveau `Lesson` (statut Draft), même `TranslationGroupId` (créé si absent sur la source), `Language = targetLanguage`, **copie des `ContentBlocks`** ordonnés, slug régénéré, auteur = appelant.
   - Retourner le mini-cours dupliqué (slug) pour redirection vers son édition.
6. **Langues du module** : exposer `module.languages = DISTINCT(lessons.Language)` dans le DTO module (calcul agrégé). Le module détaille ainsi toutes les langues qu'il couvre.
7. **Autorisation** : réservé MODDER+/auteur, cohérent avec l'éditeur existant.

### Back — export/import (feature 14)
8. Déplacer `Language` de `ModuleNode` → `LessonNode` (ajouter `Language` à `LessonNode`).
9. **Bump `SchemaVersion`** ; gérer l'import des archives anciennes (langue au niveau module → propager à chaque leçon) pour rétro-compat, ou refus net documenté.

### Front
10. **Éditeur de leçon** (`components/tutorial/lesson-editor/`) : champ langue du mini-cours ; bouton **« Traduire »** par mini-cours → appelle l'endpoint puis redirige vers l'édition de la copie.
11. **Module-editor / module-detail** : retirer la sélection de langue au niveau module (ou la rendre « défaut ») ; afficher la liste des langues dérivées des mini-cours (drapeaux/badges).
12. **Switcher de traduction** : naviguer entre versions d'un mini-cours via `TranslationGroupId`.

## Points d'attention

- **Intégrité** : un `TranslationGroupId` ne doit pas contenir deux mini-cours de **même langue** (contrainte logique + message d'erreur).
- **Données existantes** : backfill obligatoire avant `NOT NULL` ; tester sur copie de base.
- **Cohérence module** : un module peut désormais mélanger des mini-cours de langues différentes → vérifier l'affichage du curriculum et le filtrage (cf. [PP-G1](./PP-G1-gestion-langues-filtres.md)).
- **i18n / a11y** : libellés « Traduire », sélecteur de langue cible, drapeaux avec alternative texte.
- `graphify update .` après modification ; tests unitaires (duplication, doublon de langue refusé, agrégation des langues, import legacy).

## Critères d'acceptation

- La langue est portée par le mini-cours ; `Lesson.Language` peuplé pour les données existantes.
- « Traduire » duplique un mini-cours dans la langue cible (blocs copiés, même groupe), puis ouvre son édition.
- Le module liste automatiquement les langues de ses mini-cours.
- Doublon de langue dans un groupe refusé avec message clair.
- Export/import cohérent avec le nouveau modèle (SchemaVersion à jour, archives anciennes gérées).
- Migration appliquée sans perte ; tests verts.
