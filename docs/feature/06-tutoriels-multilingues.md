# 06 · Tutoriels multilingues

> Phase 1 — Feature · Dépend de : refacto terminé · Débloque : [09 SEO](./09-preprod-seo.md) (hreflang)

## Objectif

Sur un tutoriel, permettre de **définir la langue** du contenu et d'**ajouter d'autres versions du cours dans d'autres langues**, reliées entre elles (le lecteur peut basculer d'une langue à l'autre).

## État existant (socle déjà posé)

- `Module.Language` (BCP-47) + `Module.TranslationGroupId` (Guid partagé entre versions traduites).
- `Lesson.TranslationGroupId` (idem au niveau leçon).
- `User.PreferredLanguage` + `SupportedLanguages` + `I18nController` (`/api/i18n/languages`, `/detect`) + `ILanguageResolver`.
- Front : routing localisé par langue, préfixe d'URL, `loc-link`, intégration SSR (commit `feat(front/i18n)`).

→ Le modèle de données est prêt. Il reste l'**UX de gestion des traductions** et le **switch de langue sur la page tuto**.

## Dépendances

- **Amont** : refacto + socle i18n existant.
- **Aval** : feature 09 (SEO) génère les balises `hreflang` à partir des `TranslationGroupId`.

## Étapes principales

### Backend
1. Endpoints de gestion des traductions :
   - `POST /api/modules/{id}/translations` (crée une version dans une autre langue, même `TranslationGroupId`).
   - `GET /api/modules/{slug}?lang=xx` et résolution : si la langue demandée n'existe pas, fallback + indication des langues disponibles.
   - `GET .../translations` : lister les langues disponibles d'un groupe.
2. Idem au niveau `Lesson` (les leçons héritent de la langue du module).
3. Validation : une seule version par langue dans un `TranslationGroupId` ; langue ∈ `SupportedLanguages`.
4. Exposer, dans le DTO de lecture, la liste `{ lang, slug, available }` pour le switcher.

### Frontend
1. Éditeur : sélecteur de langue du module + action « ajouter une traduction » (clone la structure, à traduire).
2. Page de lecture : **switcher de langue** du tuto (distinct du switcher d'UI), basé sur les versions disponibles du `TranslationGroupId`.
3. Pré-sélection selon `PreferredLanguage` / langue d'UI, avec fallback clair (« cette leçon n'est pas encore traduite en X »).

## Fichiers impactés

- `back/API Layer/Controllers/Tutorial/` (endpoints traductions)
- `back/Infrastructure/Services/Application/Tutorial/`
- `back/API Layer/Dtos/Tutorial/` (langues disponibles)
- `front/src/app/components/tutorial/` (éditeur + switcher de version)
- `front/src/app/services/request/tutorial/lesson.service.ts`

## Points d'attention

- **Slugs** : décider de la stratégie d'URL (slug par langue + préfixe `/{lang}/...` déjà en place).
- **Statuts indépendants** : une traduction peut être en brouillon alors que l'original est publié.
- **Cohérence de structure** : ne pas imposer une structure identique entre langues, mais relier au niveau `TranslationGroupId`.
- **Fallback** : toujours afficher quelque chose (langue par défaut) plutôt qu'un 404 si la traduction manque.
- **SEO** : indispensable pour la feature 09 (`hreflang`, `og:locale`).

## Critères d'acceptation

- Un auteur crée un module en FR puis ajoute une version EN reliée.
- Le lecteur bascule FR↔EN sur la page du tuto.
- Une langue manquante affiche un fallback explicite, pas une erreur.
- Les versions partagent bien le même `TranslationGroupId`.
