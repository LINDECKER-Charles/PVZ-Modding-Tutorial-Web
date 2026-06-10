# FIX-PREPROD-3 — 3ᵉ lot de correctifs avant pré-prod

> Troisième vague de correctifs (après [FIX-PREPROD](./FIX-PREPROD-backlog.md) et [FIX-PREPROD-2](./FIX-PREPROD-2-backlog.md)), issue de la revue du pipeline d'images serveur. Bloc **à part**, à solder avant la pré-prod (07→10) et les tests.
>
> **Index du lot** : chaque `PP3-*` a sa **fiche d'implémentation détaillée** dédiée (liens ci-dessous), à donner telle quelle à Claude Code.
>
> Réf. : [plan global](../PLAN-IMPLEMENTATION-GLOBAL.md) · [diagramme](../diagramme-dependances.md) · [1er lot FIX-PREPROD](./FIX-PREPROD-backlog.md) · [2ᵉ lot FIX-PREPROD-2](./FIX-PREPROD-2-backlog.md)

## Principe directeur (rappel, non négociable)

Propre, ergonomique, charté, **sans émoji** (SVG `currentColor` / sprites PvZ), **i18n**, **a11y**, **feedback** clair. Réutiliser les composants partagés ([24](./24-design-system-composants-partages.md)).

---

## PP3-I1 · Upload — supprimer réellement le format brut + Sharp sur les avatars

Re-fix de [PP2-I1](./PP2-I1-upload-suppression-format-brut.md) et de la [feature 18](./18-avatars-formats-alternatifs.md). Deux symptômes constatés après coup : (1) l'original brut (`x.png`) **reste sur disque** après génération des dérivés WebP ; (2) les **photos de profil** ne reçoivent pas de formats alternatifs Sharp. Le pipeline (génération + suppression + endpoint blob `?w=` + `<picture>`/`srcset` sur `app-avatar`) est **déjà câblé de bout en bout dans l'arbre de travail** : l'action est de **finaliser / committer / diagnostiquer**, pas de reconstruire. Causes plausibles : travail PP2-I1 **non commité** (suppression vérifiée absente de `HEAD`) et/ou **échec silencieux de Sharp** (repli qui conserve l'original ET ne produit aucun dérivé). → **Fiche** : [PP3-I1](./PP3-I1-upload-suppression-brute-avatars-sharp.md)

---

## Récapitulatif

| # | Fix | Domaine | Type | Priorité | Fiche |
|---|-----|---------|------|----------|-------|
| PP3-I1 | Suppression effective du format brut + Sharp sur avatars | Upload / Stockage | back (+front léger) | moyenne | [fiche](./PP3-I1-upload-suppression-brute-avatars-sharp.md) |

**Rappel** : un fix n'est « fait » que s'il est propre, ergonomique, sans émoji, traduit, accessible et responsive.
