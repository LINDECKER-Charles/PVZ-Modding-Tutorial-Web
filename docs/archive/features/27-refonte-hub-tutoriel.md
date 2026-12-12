# 27 · Refonte Hub tutoriel (curriculum) — design + complétion

> Phase 1 — Feature (refonte design) · Dépend de : [24 Design-system](24-design-system-composants-partages.md) · Réf. design : `design/app/tutorial.jsx`

## Objectif

Appliquer le design au **hub tutoriel** (`/tutorial`, `CurriculumComponent`). Le code est déjà très complet fonctionnellement : les écarts sont surtout **visuels** + quelques détails de carte. Ne rien régresser.

## À implémenter (présent dans le DESIGN, manquant dans le code)

- **Hero `PageHead`** + kicker « U+1F331 Learning path » (au lieu du header plat).
- **Carte « Resume » enrichie** : méta complète (`Module 1 · Lesson 3 · ~12 min · 2 U+2600`) + badge « Resume where you left off ».
- **Badge doré « yin-yang Fused »** sur les leçons terminées (au lieu d'un simple check).
- **Coût en soleils par leçon** affiché dans le sous-titre (cohérence libellé « sun cost »).
- **Ligne inline « ＋ Add a mini-course »** en bas de chaque module (MODDER) ; **boutons-icônes** module (→ aperçu, ✎ édition).
- **États mascottés** (composant 24) : empty global vs empty « pas de contenu dans cette langue », **skeleton** de chargement, **error + retry** (au lieu de textes plats).
- **Drapeaux de langues** sur la carte module (en complément du `TranslationSwitcher`).

## À préserver (présent dans le code, absent du design)

**Progression réelle** (`ProgressService`, gating « within-module-then-module-order », reprise calculée), **drag-drop persistant** modules ET leçons (mode réorg MODDER), **filtre langue** branché backend (sync UI↔contenu, garde anti-race), **`TranslationSwitcher`**, **toggle drafts** + gating MODDER + statut `archived`, **numérotation `i.j`** + a11y, **TOC latéral repliable**.

## Fichiers impactés

- `front/src/app/components/tutorial/curriculum/`
- Composants partagés (feature 24)

## Points d'attention

- **Aucune implication backend** : toutes les données nécessaires sont déjà exposées (difficulté, `readingMinutes`, translations, status, progress).
- **Travail front-only** : habillage + 3 états manquants + 2-3 détails de carte. Ne pas toucher au gating/progression.
- **i18n / thèmes / a11y** maintenus.

## Critères d'acceptation

- Le hub reflète la charte (hero, cartes module/leçon parchemin, resume enrichie, badges Fused/soleils).
- Les états vide/chargement/erreur sont illustrés (mascottes + retry).
- Progression, drag-drop, filtre langue, drafts et TranslationSwitcher restent intacts.
