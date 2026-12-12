# 10 · Check final i18n

> Phase 2 — Pré-prod · Dépend de : **toutes les features** · Débloque : [11 Tests unitaires](./11-test-unitaires-coverage.md)

## Objectif

Vérifier que **tous les textes statiques** de l'application ont bien une **clé de traduction** (aucun texte en dur), dans toutes les langues supportées — y compris les textes introduits par les features 01→09.

## État existant

- Socle i18n complet : routing localisé, préfixe d'URL, `loc-link`, SSR, `SupportedLanguages`, `User.PreferredLanguage`, `I18nController`.
- Les nouvelles features ont ajouté des textes (uploads, messagerie, notifications, modération, légal, meta SEO) → c'est ce qu'il faut auditer.

## Dépendances

- **Amont** : toutes les features 01→09 terminées (sinon l'audit est incomplet).
- **Aval** : tests (phase 3).

## Étapes principales

1. **Lint i18n** : activer/relancer la détection de texte non extrait (Angular i18n extraction, ou règle ESLint type `@angular-eslint/template/i18n`) → repérer les chaînes en dur dans les templates.
2. **Parcours manuel** des nouveaux écrans : forum (upload), messagerie, centre de notifications, actions de modération, pages légales, libellés SEO.
3. **Complétude des catalogues** : vérifier que chaque clé existe dans **toutes** les langues actives ; détecter les clés manquantes/orphelines.
4. **Côté backend** : s'assurer que les messages renvoyés à l'utilisateur (notifications, erreurs `ProblemDetails`) sont traduisibles (clé + params, pas une phrase figée) — point critique soulevé en features 04/05.
5. Corriger : externaliser les textes restants, ajouter les traductions manquantes.

## Fichiers impactés

- Fichiers de catalogue i18n (toutes langues)
- Templates Angular avec textes en dur
- Backend : messages de notification/erreur (features 04/05)
- Config de lint i18n

## Points d'attention

- **Pièges fréquents** : attributs (`aria-label`, `alt`, `placeholder`, `title`), messages d'erreur de formulaire, toasts, dates/nombres (formats localisés), pluriels.
- **Backend** : ne jamais renvoyer une phrase déjà traduite côté serveur si la langue cliente peut différer — renvoyer une clé.
- **Pseudo-localisation** : utile pour repérer visuellement les textes non traduits.

## Critères d'acceptation

- Le lint i18n ne remonte aucune chaîne en dur.
- Toutes les clés existent dans toutes les langues actives (zéro clé manquante).
- Un parcours dans une langue secondaire n'affiche aucun texte dans la langue par défaut.
