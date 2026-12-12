# 33 · Système de modération global + modèle de rôles

> Phase 1 — Feature · Dépend de : refacto terminé · Étend : [05 Rôle modérateur](./05-role-moderateur.md) · Lié à : [34 Signalement](./34-systeme-signalement.md)

## Objectif

Mettre en place un **modèle de rôles complet** distinguant la **modération** (forum/commentaires/MP) de la **création de contenu** (tutoriels), et brancher la modération de façon cohérente sur ce modèle.

## Modèle de rôles cible

```
SUPER_ADMIN  >  ADMIN  >  MODÉRATEUR  >  MODDEUR  >  USER        (+ BANNED = état, rang 0)
```

- **USER** : utilisateur standard.
- **MODDEUR** (= `MODDER` actuel, renommé) : **crée/édite des tutoriels** (contribution de contenu). Pas de pouvoir de modération.
- **MODÉRATEUR** (nouveau) : **modère** — masquer/supprimer commentaires et sujets, geler un compte, traiter les signalements ([34](./34-systeme-signalement.md)). Pas de création de tuto par défaut.
- **ADMIN** : modération + gestion utilisateurs + stockage/logs.
- **SUPER_ADMIN** : tout + gestion des admins.
- **BANNED** : compte gelé (rang 0), ne peut rien faire.

> **À valider (PO)** : un MODÉRATEUR peut-il aussi créer des tutoriels ? Par défaut **non** (séparation nette des casquettes). Si oui, la garde de contribution devra l'inclure explicitement.

## État existant (audit)

`Domain/Authorization/Roles.cs` : `USER, BANNED, MODDER, ADMIN, SUPER_ADMIN`. Rangs SuperAdmin=4 / Admin=3 / **Modder=2** / User=1 / Banned=0. Policies `ModderPolicy` (MODDER+) et `AdminPolicy` (ADMIN+). `CanActOn` = rang strictement supérieur. Aujourd'hui `MODDER` cumule **création tuto** (`TutorialContent.CanContribute = rang ≥ MODDER`) **ET** accès à la file de signalements (`AdminReportsController` en `ModderPolicy`) — c'est exactement la confusion à lever.

## Étapes principales

### Backend
1. **Renommer `MODDER` → `MODDEUR`** partout : `Roles.cs` (constantes, `Rank`, `IsValid`, `PublicRole`, policies), libellés i18n. **Migration de données** : `UPDATE Users SET Role='MODDEUR' WHERE Role='MODDER'`.
2. **Ajouter `MODERATEUR`** avec un rang **entre MODDEUR et ADMIN**. Renuméroter : SuperAdmin=5, Admin=4, **Moderateur=3**, Moddeur=2, User=1, Banned=0. `CanActOn` (comparaison de rang) reste valable.
3. **Découpler les policies** :
   - `ModerationPolicy = MODERATEUR, ADMIN, SUPER_ADMIN` → masquer/supprimer/résoudre, gel de compte, file de signalements.
   - Contribution tuto (`TutorialContent.CanContribute`) : garder **MODDEUR + ADMIN + SUPER_ADMIN** (garde explicite, **hors** MODERATEUR si on retient la séparation). `CanDelete` reste ADMIN+.
4. Appliquer `ModerationPolicy` sur : `AdminReportsController` (aujourd'hui `ModderPolicy`), endpoints de masquage/suppression forum, gel de compte ([05](./05-role-moderateur.md)).

### Frontend
1. `models/.../roles.ts` : ajouter `MODERATEUR`, renommer `MODDER→MODDEUR`, mettre à jour `RANK`, `isModderRole→isModdeurRole`, ajouter `isModeratorRole`.
2. Guards : renommer `isModderGuard`, ajouter `isModeratorGuard`. `AuthService` : `isModeratorSignal`.
3. Ouvrir la section `admin/moderation` aux **MODÉRATEUR+** (aujourd'hui `isAdminGuard`).
4. Affichage conditionnel : actions tuto sur MODDEUR+, actions de modération sur MODÉRATEUR+.

## Fichiers impactés

- `back/Domain/Authorization/Roles.cs`, `Infrastructure/Services/.../TutorialContent.cs`, controllers de modération + `AdminReportsController`, migration EF/SQL
- `front/.../models/roles.ts`, guards, `AuthService`, `admin.routes.ts`, composants tuto/admin
- Fichiers i18n (libellés de rôles)

## Points d'attention

- **Migration sans rupture** : `MODDER→MODDEUR` sur les comptes existants ; `MODERATEUR` est attribué manuellement (nouveau).
- **Cohérence back/front** : les deux miroirs de rôles/rangs doivent rester synchronisés.
- **`CanActOn`** : un MODÉRATEUR ne peut pas agir sur un MODÉRATEUR/ADMIN/SUPER_ADMIN (rang strictement supérieur requis).
- **Régression** : vérifier tous les usages de `ModderPolicy`/`isModderGuard` après renommage.

## Critères d'acceptation

- Les 5 rôles (+ BANNED) existent avec la hiérarchie cible, back et front synchronisés.
- Modération (masquage, gel, signalements) réservée à MODÉRATEUR+ ; création tuto à MODDEUR+.
- Migration des comptes `MODDER→MODDEUR` appliquée ; aucun usage cassé après renommage.
