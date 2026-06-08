# 07 · Page de mentions légales

> Phase 2 — Pré-prod · Dépend de : — · Débloque : [09 SEO](./09-preprod-seo.md) (liens footer)

## Objectif

Publier les **mentions légales** (et pages associées : politique de confidentialité / RGPD, CGU, cookies) requises avant mise en ligne.

## État existant

- Routing front + i18n en place → la page doit exister dans chaque langue supportée.
- Aucune page légale dédiée à ce jour.

## Dépendances

- **Amont** : aucune (réalisable tôt).
- **Aval** : feature 09 (SEO) référence ces pages dans le footer/sitemap.

## Étapes principales

### Contenu (hors-code)
1. Rédiger : éditeur/hébergeur, contact, propriété intellectuelle, politique de confidentialité (RGPD : données collectées, base légale, durée, droits, DPO/contact), cookies, CGU.
2. Faire valider le contenu juridique (responsabilité hors périmètre dev — fournir un gabarit à compléter par Charles).

### Frontend
1. Routes `/{lang}/mentions-legales`, `/{lang}/confidentialite`, `/{lang}/cgu` (composants statiques).
2. Liens dans le footer (toutes pages).
3. Bannière cookies si tracking/analytics (consentement).
4. Tous les textes via clés i18n (feature 10).

## Fichiers impactés

- `front/src/app/components/misc/` (pages légales)
- Configuration de routing front
- Footer partagé
- Fichiers de traduction i18n

## Points d'attention

- **Non-juridique** : Claude fournit un gabarit ; le contenu doit être validé par une personne compétente.
- **RGPD** : si analytics/cookies non essentiels → consentement préalable obligatoire.
- **i18n** : pages disponibles dans toutes les langues actives.
- **Accessibilité** : pages testées en feature 12.

## Critères d'acceptation

- Pages légales accessibles depuis le footer, dans chaque langue.
- Bannière cookies fonctionnelle si tracking présent.
- Aucun texte en dur (clés i18n).
