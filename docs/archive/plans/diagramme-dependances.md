# Diagramme de dépendances — Roadmap post-refacto

Ce document fixe **l'ordre d'implémentation** des fonctionnalités prévues après le refacto (`PLAN-REFACTORING.md`). Chaque nœud renvoie à sa fiche détaillée dans [`docs/feature/`](../features/).

> Hypothèse de départ : le refacto de `PLAN-REFACTORING.md` est terminé (extraction `userId`, `ProblemDetails`, repositories par agrégat, pagination généralisée). Tout ce qui suit s'appuie sur cette base assainie.

> 🔧 **Lot de corrections** : en parallèle des features, un backlog de fixes investigués est consolidé dans [`feature/FIX-backlog.md`](../features/FIX-backlog.md) — dont **FIX-1 critique** (3 fichiers tronqués non committés qui cassent le téléchargement des logs et l'affichage des médias) à traiter en premier. Tout le travail doit respecter le **principe ergonomie & design** (zéro émoji, SVG/sprites, composants chartés) rappelé en tête de ce fichier.

## Principe

Trois phases successives. On ne démarre une phase que lorsque la précédente est stabilisée, mais **à l'intérieur d'une phase** certains chantiers sont parallélisables (cf. flèches du graphe).

1. **Phase 1 — Features** : les 6 fonctionnalités produit.
2. **Phase 2 — Pré-prod** : durcissement avant mise en ligne.
3. **Phase 3 — Tests** : couverture, accessibilité, charge.

## Graphe de dépendances

```mermaid
graph TD
    subgraph P0["Pré-requis"]
        REFACTO["Refacto terminé<br/>(PLAN-REFACTORING.md)"]
    end

    subgraph P1["Phase 1 — Features"]
        F1["01 · Upload images<br/>Forum + Tuto"]
        F2["02 · Sharp + formats alternatifs<br/>+ description SEO"]
        F3["03 · Messagerie<br/>entre utilisateurs"]
        F4["04 · Système de notifications"]
        F5["05 · Rôle modérateur<br/>masquer/supprimer + gel compte"]
        F6["06 · Tutoriels multilingues"]
        F14["14 · Export / Import<br/>Module JSON"]
        F15["15 · Éditeur : palette<br/>de blocs sticky"]
        F16["16 · Photos dans<br/>les messages privés"]
        F17["17 · Admin : téléchargement<br/>des logs"]
        F18["18 · Formats alternatifs<br/>avatars"]
        F19["19 · Admin : poids wwwroot"]
        F20["20 · Modération : MP +<br/>images d'un utilisateur"]
    end

    subgraph P2["Phase 2 — Pré-prod"]
        PP1["07 · Page mentions légales"]
        PP5["21 · Formulaire de contact"]
        PP2["08 · Sharp assets statiques"]
        PP3["09 · Mise en place SEO"]
        PP4["10 · Check final i18n"]
    end

    subgraph P3["Phase 3 — Tests"]
        T1["11 · Tests unitaires 85%<br/>back + front"]
        T2["12 · A11y · Playwright · Lighthouse"]
        T4["22 · Vérif responsive"]
        T5["23 · Contrast checker<br/>clair + sombre"]
        T3["13 · Tests de charge"]
    end

    REFACTO --> F1
    REFACTO --> F4
    REFACTO --> F6

    F1 --> F2
    F4 --> F3
    F4 --> F5
    F2 -.option.-> F1
    F1 --> F14
    F6 --> F14
    F2 --> F18
    F1 --> F16
    F3 --> F16
    F1 --> F20
    F3 --> F20
    F5 --> F20
    REFACTO --> F15
    REFACTO --> F17
    REFACTO --> F19

    PP1 --> PP5

    F1 --> PP3
    F2 --> PP2
    F2 --> PP3
    F6 --> PP3

    F1 & F2 & F3 & F4 & F5 & F6 & F14 & F15 & F16 & F17 & F18 & F19 & F20 --> PP4
    PP1 --> PP3

    F1 & F2 & F3 & F4 & F5 & F6 & F14 & F15 & F16 & F17 & F18 & F19 & F20 --> T1
    PP1 & PP2 & PP3 & PP4 & PP5 --> T2
    T1 --> T2
    T1 --> T4
    T1 --> T5
    T2 --> T4
    T2 --> T5
    F3 & F4 --> T3
    T1 --> T3

    classDef done fill:#2d6a4f,stroke:#1b4332,color:#fff;
    classDef feat fill:#1e3a5f,stroke:#0d1b2a,color:#fff;
    classDef pre fill:#5f3a1e,stroke:#3a2310,color:#fff;
    classDef test fill:#4a1e5f,stroke:#2d0d3a,color:#fff;
    class REFACTO done;
    class F1,F2,F3,F4,F5,F6,F14,F15,F16,F17,F18,F19,F20 feat;
    class PP1,PP2,PP3,PP4,PP5 pre;
    class T1,T2,T3,T4,T5 test;
```

## Ordre d'implémentation recommandé

| # | Élément | Dépend de | Pourquoi cet ordre | Fiche |
|---|---------|-----------|--------------------|-------|
| 01 | Upload images (Forum + Tuto) | Refacto | Brique fondatrice : pipeline d'upload réutilisé par le reste. `FileUploadService` existe déjà (validation magic-number). | [01](../features/01-upload-images-forum-tuto.md) |
| 02 | Sharp + formats alternatifs + description SEO | 01 | Se branche sur le pipeline d'upload : génère AVIF/WebP et capture l'`alt`/description à l'upload. | [02](../features/02-sharp-formats-alternatifs-seo.md) |
| 03 | Messagerie entre utilisateurs | 04 (idéalement) | Consomme le hub SignalR et le système de notifications pour l'UX temps réel. `FriendRequest` existe déjà. | [03](../features/03-messagerie.md) |
| 04 | Système de notifications | Refacto | Entité `Notification` + `NotificationHub` SignalR déjà câblés. Brique transverse consommée par messagerie, modération, forum. | [04](../features/04-notifications.md) |
| 05 | Rôle modérateur | 04 | Notifie l'utilisateur lors d'un gel/masquage. Rôles `MODDER`/`BANNED` + `CanActOn` + file de modération admin déjà présents. | [05](../features/05-role-moderateur.md) |
| 06 | Tutoriels multilingues | Refacto | Indépendant. `TranslationGroupId`/`Language` déjà sur `Module`/`Lesson`, routing i18n front déjà en place. | [06](../features/06-tutoriels-multilingues.md) |
| 14 | Export / Import Module JSON | 01, 06 | Sérialise un module complet (leçons + blocs + médias). A besoin du modèle de contenu, de l'upload (médias) et du multilingue (groupe de traduction). | [14](../features/14-export-import-module-json.md) |
| 18 | Formats alternatifs avatars | 02 | Étend le pipeline Sharp aux photos de profil (`UserUploadService`). | [18](../features/18-avatars-formats-alternatifs.md) |
| 16 | Photos dans les messages privés | 03, 01 | Réutilise la messagerie + le pipeline d'upload/Sharp dans le fil de MP. | [16](../features/16-photos-messages-prives.md) |
| 20 | Modération : MP + images d'un utilisateur | 05, 03, 01 | Vues de modération agrégeant messages privés et images uploadées. Données sensibles → audit. | [20](../features/20-moderation-messages-images-utilisateur.md) |
| 33 | Système de modération + rôles (SUPER_ADMIN/ADMIN/MODÉRATEUR/MODDEUR/USER) | 05 | Sépare modération (forum/MP) et création tuto. Renomme MODDER→MODDEUR, ajoute MODÉRATEUR. | [33](../features/33-systeme-moderation-roles.md) |
| 34 | Système de signalement (poste/commentaire/MP) + page dédiée | 33 | Généralise `TopicReport`, ajoute report commentaire/MP, file mod/admin avec traitement. | [34](../features/34-systeme-signalement.md) |
| 15 | Éditeur : palette de blocs sticky | Refacto | Front-only, indépendant. Améliore l'éditeur de leçon existant. | [15](../features/15-editeur-menu-blocs-sticky.md) |
| 17 | Admin : téléchargement des logs | Refacto | Indépendant. Endpoint admin d'export des logs/audit. | [17](../features/17-admin-telechargement-logs.md) |
| 19 | Admin : poids wwwroot | Refacto | Indépendant. Stats de stockage (utile vu la hausse d'uploads). | [19](../features/19-admin-poids-wwwroot.md) |
| 07 | Page mentions légales | — | Indépendant, peut être fait tôt. Alimente le SEO (liens footer). | [07](../features/07-preprod-mentions-legales.md) |
| 21 | Formulaire de contact | 07 | Footer + admin + email aux administrateurs. Réutilise le service email et le footer. | [21](../features/21-preprod-formulaire-contact.md) |
| 08 | Sharp assets statiques | 02 | Réutilise le pipeline Sharp de la feature 02 sur les assets du repo. | [08](../features/08-preprod-sharp-assets-statiques.md) |
| 09 | Mise en place SEO | 01, 02, 06, 07 | A besoin des images (`og:image`, `alt`), du multilingue (`hreflang`) et de la page légale. `meta.service` + `sitemap.service` existent. | [09](../features/09-preprod-seo.md) |
| 10 | Check final i18n | toutes features | Vérifie que **tous** les textes statiques ont une clé — donc après que toutes les features ont introduit leurs textes. | [10](../features/10-preprod-check-i18n.md) |
| 11 | Tests unitaires 85% | toutes features | On fige le comportement une fois les features stabilisées. | [11](../features/11-test-unitaires-coverage.md) |
| 12 | A11y · Playwright · Lighthouse | 11 + pré-prod | E2E sur des parcours complets, après que SEO/i18n/pages sont en place. | [12](../features/12-test-accessibilite-e2e-lighthouse.md) |
| 22 | Vérif responsive | 11, 12 | Réutilise le harnais Playwright en multi-viewport sur tous les écrans clés. | [22](../features/22-test-responsive.md) |
| 23 | Contrast checker (clair + sombre) | 11, 12 | axe-core `color-contrast` + audit des tokens dans les deux thèmes. | [23](../features/23-test-contraste-themes.md) |
| 13 | Tests de charge | 11, 03, 04 | Cible les goulots : SignalR (messagerie/notifs) et requêtes DB. | [13](../features/13-test-charge.md) |

## Lecture des dépendances clés

- **04 avant 03** : la messagerie réutilise le hub SignalR et le centre de notifications. Construire les notifications d'abord évite de recâbler le temps réel deux fois. *(Si tu préfères suivre l'ordre de ta liste — 03 puis 04 — c'est possible, mais prévois alors le hub `NotificationHub` partagé dès la messagerie.)*
- **01 avant 02** : Sharp se greffe sur l'upload existant ; sans pipeline d'upload, pas de dérivés à générer.
- **02 avant 08** : le même service Sharp sert pour l'upload utilisateur (02) puis pour les assets statiques du build (08).
- **01 + 06 avant 14** : l'export/import d'un module embarque ses médias (upload, feature 01) et doit savoir traiter les versions traduites (`TranslationGroupId`, feature 06). À faire en fin de Phase 1, une fois le modèle de contenu figé.
- **Tout avant 10 et 11** : le check i18n et la couverture de tests valident l'existant, ils viennent en clôture de chaque bloc.

---

## Refonte design & complétion des pages (features 24–31)

Chantier distinct issu de l'analyse d'écart entre les maquettes **Claude Design** (dossier `design/`) et le code actuel. Objectif : **appliquer le nouveau design** ET **implémenter les features présentes dans la maquette mais absentes du code**, **sans régresser** les acquis (le code est souvent plus avancé que la maquette : i18n, temps réel, modération, versions, multilingue).

> Ces features touchent surtout le **front**. Elles partagent toutes un **socle de composants** (feature 24). Elles peuvent être menées **en parallèle** des chantiers backend 01→06 ; certaines s'appuient dessus pour leurs implications backend (voir colonne « backend »).

```mermaid
graph TD
    DS["24 · Design-system<br/>composants partagés PvZ"]
    ST["32 · Style global / charte<br/>(+ purge émojis)"]
    P25["25 · Forum (liste)"]
    P26["26 · Détail Question"]
    P27["27 · Hub tutoriel"]
    P28["28 · Détail module<br/>(page déjà créée, à relier)"]
    P29["29 · Éditeur de leçon"]
    P30["30 · Messagerie"]
    P31["31 · Notifications"]

    DS --> ST
    DS --> P25 & P26 & P27 & P28 & P29 & P30 & P31
    ST -.socle visuel.-> P25 & P26 & P27 & P28 & P29 & P30 & P31
    P27 -.gating à factoriser.-> P28

    classDef ds fill:#1e3a5f,stroke:#0d1b2a,color:#fff;
    classDef pg fill:#3a5f1e,stroke:#1b2a0d,color:#fff;
    class DS,ST ds;
    class P25,P26,P27,P28,P29,P30,P31 pg;
```

| # | Page | Réf. design | Backend impliqué | Fiche |
|---|------|-------------|------------------|-------|
| 24 | Design-system (socle) | `shared.jsx`, `components.jsx` | — | [24](../features/24-design-system-composants-partages.md) |
| 32 | Style global / charte (+ purge émojis) | `pvzf-*.css`, `charte-graphique.md` | — | [32](../features/32-style-global-charte.md) |
| 25 | Forum (liste) | `forum-page.jsx` | vues, `isHot`, `myVote` sur liste (optionnel) | [25](../features/25-refonte-forum-liste.md) |
| 26 | Détail Question | `topic-page.jsx` | bookmark, report, tri commentaires | [26](../features/26-refonte-detail-question.md) |
| 27 | Hub tutoriel | `tutorial.jsx` | aucun | [27](../features/27-refonte-hub-tutoriel.md) |
| 28 | Détail module (à créer) | `module.jsx` | aucun (`getBySlug` prêt) | [28](../features/28-page-detail-module.md) |
| 29 | Éditeur de leçon | `lesson-editor.jsx` | aucun | [29](../features/29-refonte-editeur-lecon.md) |
| 30 | Messagerie | `messages.jsx` | présence en ligne, `role`, pièces jointes (→ 16) | [30](../features/30-refonte-messagerie.md) |
| 31 | Notifications | `notifications.jsx` | `actorRole`, filtre par type, `DELETE /{id}` | [31](../features/31-refonte-notifications.md) |

Liens transverses : **30** complète [03](../features/03-messagerie.md)/[16](../features/16-photos-messages-prives.md) ; **31** complète [04](../features/04-notifications.md) ; **26** alimente la modération ([05](../features/05-role-moderateur.md)) via le signalement ; **29** mutualise la barre sticky avec [15](../features/15-editeur-menu-blocs-sticky.md).

**Principe directeur (toutes ces fiches)** : le code dépasse souvent la maquette. On applique l'habillage et on ajoute les éléments manquants, mais on **préserve** systématiquement le temps réel SignalR, l'i18n (pas de texte en dur, pas de HTML figé), la modération, l'historique de versions, le multilingue et le gating de progression.
