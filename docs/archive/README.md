[Documentation](../README.md) › Archive

# Archive

*Documents de travail historiques : plans, spécifications, fiches de fonctionnalités, correctifs et brouillons. Conservés pour la traçabilité des décisions ; ils ne sont **plus maintenus**.*

> [!WARNING]
> Ces documents décrivent l'état du projet **au moment de leur rédaction** (pour la plupart en juin 2026, avant la dockerisation, Angular 22 et la « vague 1 » de décembre 2026). Chemins, versions et comportements peuvent avoir changé. Pour l'état actuel, partez de l'[index de la documentation](../README.md). Les émojis d'origine ont été remplacés par du texte (`OK`, `NON`, `[x]`, `U+XXXX`) conformément à la règle « zéro émoji » du projet.

- [Plans et feuilles de route](#plans-et-feuilles-de-route)
- [Lots de correctifs](#lots-de-correctifs)
- [Design](#design)
- [Spécifications d'origine](#spécifications-dorigine)
- [Brouillons de tutoriels de modding](#brouillons-de-tutoriels-de-modding)
- [Fiches de fonctionnalités](#fiches-de-fonctionnalités)
- [Divers](#divers)

---

## Plans et feuilles de route

| Document | Contenu |
|---|---|
| [Plan d'implémentation global](plans/PLAN-IMPLEMENTATION-GLOBAL.md) | Orchestrateur de la feuille de route post-refacto : liste numérotée des fonctionnalités, dépendances, statut. Point d'entrée des [fiches](#fiches-de-fonctionnalités). |
| [Diagramme de dépendances](plans/diagramme-dependances.md) | Graphe et ordre d'implémentation de cette feuille de route. |
| [Plan de refactoring](plans/PLAN-REFACTORING.md) | Audit du 8 juin 2026 (DRY, SOLID, scalabilité) et chantiers, dont le passage en zoneless. |
| [Audit de taille des fichiers](plans/AUDIT-TAILLE-FICHIERS.md) | Comptage des lignes back et front, seuils et candidats au découpage. |
| [Plan Forum et Tutoriel](plans/plan-implementation-forum-tutorial.md) | Plan d'exécution haut niveau du forum et du cursus. |

## Lots de correctifs

| Document | Contenu |
|---|---|
| [Corrections v3](correctifs/corrections-bugs-features-v3.md) | Bugs bloquants, nettoyage UI, évolutions forum, tutoriel, admin et i18n. |
| [Corrections v2](correctifs/forum-tutorial-fixes-v2.md) | Build cassé (Markdown, réactions), remontée des topics, mini-cours en blocs. |
| [Forum : réactions, éditeur, accessibilité](correctifs/forum-ux-fixes.md) | Réactions personnalisées, éditeur Markdown guidé, extraits de code accessibles, correctif de brouillon. |

## Design

| Document | Contenu |
|---|---|
| [Charte graphique](design/charte-graphique.md) | Direction artistique PvZ Fusion d'origine, palette et principes. Le système maintenu est décrit dans [Design system](../architecture/design-system.md). |
| [Assets à générer](design/assets-a-generer.md) | Liste de production des visuels et prompts de génération. |
| [Brief design Forum et Tutoriel](design/design-brief-forum-tutorial.md) | Brief remis pour la refonte de ces deux sections. |

## Spécifications d'origine

| Document | Contenu |
|---|---|
| [Système de forum](specs/forum-system.md) | Spécification d'implémentation du forum. |
| [Système de tutoriels](specs/tutorial-system.md) | Cursus, blocs préconçus, i18n des leçons. Encore cité par des commentaires du code (`docs/tutorial-system.md`, chemin antérieur). |
| [Système multilingue](specs/i18n-system.md) | Spécification de l'i18n. Version maintenue : [Internationalisation](../domaines/i18n.md). |

## Brouillons de tutoriels de modding

Premiers textes de tutoriels (en anglais), antérieurs à l'éditeur de leçons du site. Le contenu publié vit désormais en base, rédigé dans l'application.

| Document | Sujet |
|---|---|
| [Required tools](tutoriels/required-tools.md) | Outils nécessaires (PvZ Fusion, Visual Studio, .NET). |
| [Install BepInEx](tutoriels/install-bepinex.md) | Installer le chargeur de mods BepInEx. |
| [Install CustomizeLib](tutoriels/install-customizelib.md) | Installer la bibliothèque CustomizeLib. |
| [Creating your first mod](tutoriels/first-mod.md) | Premier plugin BepInEx. |

## Fiches de fonctionnalités

Une fiche par élément de la feuille de route (`NN-…` : fonctionnalités, `FIX-…` : lots de correctifs, `PP-…`, `PP2-…`, `PP3-…` : correctifs de pré-production). Le numéro 39 (tests de sécurité) n'a jamais été rédigé.

| Fiche | Sujet |
|---|---|
| [01](features/01-upload-images-forum-tuto.md) | Upload d'images (forum et tutoriel) |
| [02](features/02-sharp-formats-alternatifs-seo.md) | Formats alternatifs d'images et description SEO |
| [03](features/03-messagerie.md) | Messagerie entre utilisateurs |
| [04](features/04-notifications.md) | Notifications |
| [05](features/05-role-moderateur.md) | Rôle modérateur |
| [06](features/06-tutoriels-multilingues.md) | Tutoriels multilingues |
| [07](features/07-preprod-mentions-legales.md) | Mentions légales |
| [08](features/08-preprod-sharp-assets-statiques.md) | Dérivés d'images des assets statiques |
| [09](features/09-preprod-seo.md) | Mise en place du SEO |
| [10](features/10-preprod-check-i18n.md) | Contrôle final i18n |
| [11](features/11-test-unitaires-coverage.md) | Tests unitaires et couverture 85 % |
| [12](features/12-test-accessibilite-e2e-lighthouse.md) | Accessibilité, Playwright, Lighthouse |
| [13](features/13-test-charge.md) | Tests de charge |
| [14](features/14-export-import-module-json.md) | Export et import d'un module en JSON |
| [15](features/15-editeur-menu-blocs-sticky.md) | Menu d'outils collant de l'éditeur |
| [16](features/16-photos-messages-prives.md) | Photos dans les messages privés |
| [17](features/17-admin-telechargement-logs.md) | Téléchargement des journaux (admin) |
| [18](features/18-avatars-formats-alternatifs.md) | Formats alternatifs des avatars |
| [19](features/19-admin-poids-wwwroot.md) | Poids de `wwwroot` (admin) |
| [20](features/20-moderation-messages-images-utilisateur.md) | Modération des messages et images d'un utilisateur |
| [21](features/21-preprod-formulaire-contact.md) | Formulaire de contact |
| [22](features/22-test-responsive.md) | Vérification responsive |
| [23](features/23-test-contraste-themes.md) | Contraste des thèmes clair et sombre |
| [24](features/24-design-system-composants-partages.md) | Composants partagés du design system |
| [25](features/25-refonte-forum-liste.md) | Refonte de la liste du forum |
| [26](features/26-refonte-detail-question.md) | Refonte du détail d'une question |
| [27](features/27-refonte-hub-tutoriel.md) | Refonte du hub tutoriel |
| [28](features/28-page-detail-module.md) | Page détail d'un module |
| [29](features/29-refonte-editeur-lecon.md) | Refonte de l'éditeur de leçon |
| [30](features/30-refonte-messagerie.md) | Refonte de la messagerie |
| [31](features/31-refonte-notifications.md) | Refonte des notifications |
| [32](features/32-style-global-charte.md) | Style global de la charte |
| [33](features/33-systeme-moderation-roles.md) | Modération globale et modèle de rôles |
| [34](features/34-systeme-signalement.md) | Signalement et page de modération |
| [35](features/35-refonte-admin-backend-analytics.md) | Admin : analytics et agrégats (back) |
| [36](features/36-refonte-admin-frontend-design.md) | Admin : application du design (front) |
| [37](features/37-traduction-module-par-copie.md) | Traduction d'un module par copie liée |
| [38](features/38-storage-explorateur-fichiers.md) | Explorateur de fichiers `wwwroot` |
| [40](features/40-storage-organisation-par-utilisateur.md) | Uploads rangés par utilisateur |
| [41](features/41-audit-seo-images-a11y-manques.md) | Audit SEO, images, JSON-LD, accessibilité |
| [FIX](features/FIX-backlog.md) | Backlog de corrections |
| [FIX-12](features/FIX-12-a11y-e2e-lighthouse.md) | Correctifs a11y, Playwright, Lighthouse |
| [FIX-PREPROD](features/FIX-PREPROD-backlog.md) | Dernier lot avant pré-production |
| [FIX-PREPROD-2](features/FIX-PREPROD-2-backlog.md) | Deuxième lot avant pré-production |
| [FIX-PREPROD-3](features/FIX-PREPROD-3-backlog.md) | Troisième lot avant pré-production |
| [PP-F1](features/PP-F1-forum-brouillons-questions.md) | Forum : séparation brouillons et questions |
| [PP-F2](features/PP-F2-vote-commentaires.md) | Forum : votes sur les commentaires |
| [PP-G1](features/PP-G1-gestion-langues-filtres.md) | Langue d'interface et filtres persistants |
| [PP-M1](features/PP-M1-messagerie-loading-upload.md) | Messagerie : chargement à l'envoi d'images |
| [PP-P1](features/PP-P1-photo-profil-manquante.md) | Photo de profil manquante |
| [PP-R1](features/PP-R1-navbar-responsive.md) | Barre de navigation responsive |
| [PP-S1](features/PP-S1-profil-prive-message.md) | Profil privé : message explicite |
| [PP-S2](features/PP-S2-pseudos-cliquables.md) | Pseudos cliquables |
| [PP-T1](features/PP-T1-tutorial-boutons-style.md) | Tutoriel : boutons sans style |
| [PP-T2](features/PP-T2-redirect-creation-module.md) | Tutoriel : redirection après création de module |
| [PP-T3](features/PP-T3-traduction-mini-cours.md) | Tutoriel : traduction portée par le mini-cours |
| [PP-T4](features/PP-T4-bibliotheque-blocs-sticky.md) | Tutoriel : bibliothèque de blocs collante |
| [PP2-F1](features/PP2-F1-doublon-pdp-card-question.md) | Photo de profil en double sur la carte de question |
| [PP2-F2](features/PP2-F2-boutons-commentaire-style.md) | Boutons de commentaire sans style |
| [PP2-I1](features/PP2-I1-upload-suppression-format-brut.md) | Upload : ne pas garder le format brut |
| [PP2-P1](features/PP2-P1-pdp-profil-public.md) | Photo absente du profil public |
| [PP2-U1](features/PP2-U1-masquer-barre-recherche-nav.md) | Masquer la recherche globale de la navigation |
| [PP3-I1](features/PP3-I1-upload-suppression-brute-avatars-sharp.md) | Suppression réelle du format brut, avatars |

## Divers

| Document | Contenu |
|---|---|
| [Informations des pages légales](mentions-legales.md) | Trace de la substitution des placeholders des pages légales (données personnelles retirées). |

---

[Documentation](../README.md)
