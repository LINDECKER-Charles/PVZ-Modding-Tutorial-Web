<img src="assets/logo-pvzfm-192.png" alt="" width="64" align="right">

# Documentation de Fusion Docs

*Tout ce qu'il faut savoir sur la plateforme de tutoriels et de forum de modding pour Plants vs. Zombies Fusion, du simple curieux à l'opérateur de production.*

La présentation courte du projet est dans le [README](../README.md) ([version française](../README.fr.md)). Cette documentation en est la version complète : une page par sujet, chaque sujet ayant **une seule page de référence** vers laquelle les autres renvoient.

> [!NOTE]
> **Langues.** Cet index et les pages ajoutées depuis (variables d'environnement, SEO, e-mails, paiements, performance, exécution des tests, recette, bascule, MCP, sauvegardes, secrets) sont en français ; les pages historiques d'architecture, de produit, de démarrage, de déploiement et de CI/CD sont en anglais. La colonne « Langue » des tableaux l'indique pour chaque page.

---

## Par où commencer

| Je veux… | Lire, dans l'ordre |
|---|---|
| Comprendre le projet sans bagage technique | [Présentation](produit/presentation.md) · [Tour des fonctionnalités](produit/fonctionnalites.md) · [FAQ](produit/faq.md) · [Glossaire](produit/glossaire.md) |
| Lancer le projet sur mon poste | [Installation](demarrage/installation.md) · [Variables d'environnement](demarrage/variables-environnement.md) · [Configuration](demarrage/configuration.md) |
| Contribuer du code | [CONTRIBUTING](../CONTRIBUTING.md) · [Tests](qualite/tests.md) · [Exécution des tests](qualite/execution-des-tests.md) |
| Travailler sur l'API | [Backend](architecture/backend.md) · [Référence API](architecture/reference-api.md) · [Modèle de données](architecture/modele-de-donnees.md) · [Sécurité](architecture/securite.md) |
| Travailler sur le front | [Frontend](architecture/frontend.md) · [Design system](architecture/design-system.md) · [i18n](domaines/i18n.md) · [SEO](domaines/seo.md) |
| Connecter une IA au site | [Serveur MCP](MCP.md) |
| Déployer ou exploiter | [Déploiement](exploitation/deploiement.md) · [CI/CD](exploitation/ci-cd.md) · [Secrets du pipeline](DEVOPS-SECRETS.md) · [Sauvegardes](SAUVEGARDES.md) |
| Signaler une faille | [SECURITY](../SECURITY.md) |

## Carte de la documentation

```mermaid
flowchart LR
    IDX(("Index")) --> DEM["Démarrage<br/>installation, configuration,<br/>variables d'environnement"]
    IDX --> PRO["Produit<br/>présentation, fonctionnalités,<br/>FAQ, glossaire"]
    IDX --> ARC["Architecture<br/>backend, frontend, design system,<br/>données, API, sécurité"]
    IDX --> DOM["Domaines<br/>i18n, SEO, e-mails,<br/>paiements, MCP"]
    IDX --> EXP["Exploitation<br/>déploiement, CI/CD, bascule,<br/>secrets, sauvegardes"]
    IDX --> QUA["Qualité<br/>tests, performance,<br/>recette manuelle"]
    IDX -.-> ARCH["Archive<br/>plans et specs historiques"]
```

---

## Toutes les pages

### Démarrage

| Page | Contenu | Langue |
|---|---|---|
| [Installation](demarrage/installation.md) | Deux parcours, Docker (trois commandes) et hors Docker (.NET, Node, PostgreSQL), points de contrôle, dépannage. | EN |
| [Configuration](demarrage/configuration.md) | Clés `appsettings` de l'API (dont `Mcp:*`, `Backup:*`), configurations de build du front, profils de lancement, ports. | EN |
| [Variables d'environnement](demarrage/variables-environnement.md) | Tableau exhaustif des variables des fichiers `compose*.yaml` et `.env*.example` : rôle, défaut, environnements, secret ou non. | FR |

### Produit

| Page | Contenu | Langue |
|---|---|---|
| [Présentation](produit/presentation.md) | Le projet en langage simple : apprendre, échanger, se connecter. | EN |
| [Tour des fonctionnalités](produit/fonctionnalites.md) | Ce que chaque rôle peut faire (visiteur, membre, moddeur, modérateur, admin, super-admin), notes techniques repliées. | EN |
| [FAQ](produit/faq.md) | Réponses courtes pour les utilisateurs et les développeurs. | EN |
| [Glossaire](produit/glossaire.md) | Termes du produit, de la technique et du projet (brouillon, MCP, infra-vps, noindex…). | EN |

### Architecture

| Page | Contenu | Langue |
|---|---|---|
| [Backend](architecture/backend.md) | Couches, démarrage, pipeline middleware exact, authentification et rôles, règle de visibilité des brouillons, services, SignalR, journalisation et audit. | EN |
| [Frontend](architecture/frontend.md) | Angular 22 standalone et zoneless, routage par langue, rendu par route, serveur SSR (`server.ts`), intercepteurs, stores, administration. | EN |
| [Design system](architecture/design-system.md) | Jetons clair et sombre, contraste WCAG 2.2 AA, focus, iconographie sans émoji, sprites, composant `app-select`, animations. | EN |
| [Modèle de données](architecture/modele-de-donnees.md) | Entités par agrégat (diagrammes ER), statuts de publication, migrations. | EN |
| [Référence API](architecture/reference-api.md) | Conventions, carte des endpoints par zone avec rôles requis et limites de débit. | EN |
| [Sécurité](architecture/securite.md) | Défense en profondeur : transport, CSP à nonce, en-têtes, cookies et jetons, limitation de débit, passerelle MCP, audit, limites connues. | EN |

### Domaines fonctionnels

| Page | Contenu | Langue |
|---|---|---|
| [Internationalisation](domaines/i18n.md) | Huit langues, catalogues et parité, chargeurs navigateur et SSR, langue du contenu, procédures. | EN |
| [SEO](domaines/seo.md) | Indexabilité par environnement, `robots.txt`, sitemaps par langue, hreflang et canonical, vrais codes HTTP, JSON-LD, partage social. | FR |
| [E-mails](domaines/e-mails.md) | E-mails transactionnels, file d'envoi, SMTP chiffré sans repli en clair, expéditeur, formulaire de contact, tests locaux. | FR |
| [Paiements](domaines/paiements.md) | Dons Stripe : parcours Checkout, webhooks signés et idempotents, données, configuration, tests avec la CLI Stripe. | FR |
| [Serveur MCP](MCP.md) | Connexion d'une IA par les administrateurs : jetons, scopes, outils, sécurité, administration. | FR |

### Exploitation

| Page | Contenu | Langue |
|---|---|---|
| [Déploiement](exploitation/deploiement.md) | Pile Docker Compose, routage nginx, calques par environnement, edge Caddy d'infra-vps, persistance, opérations manuelles. | EN |
| [CI/CD](exploitation/ci-cd.md) | Workflows GitHub Actions, construction unique et promotion par retag, portes qualité, secrets (noms seulement). | EN |
| [Secrets du pipeline](DEVOPS-SECRETS.md) | Secrets GitHub à poser, contraintes de valeurs, messagerie, prérequis de l'hôte. | FR |
| [Sauvegardes](SAUVEGARDES.md) | Sauvegardes hors hôte chiffrées (base, médias, instantanés), restauration. | FR |
| [Bascule vers infra-vps](exploitation/bascule-infra-vps.md) | Procédure de migration depuis l'ancien hébergement Apache et systemd, retour arrière. | FR |

### Qualité

| Page | Contenu | Langue |
|---|---|---|
| [Tests](qualite/tests.md) | Philosophie, lanceur unique `test.ps1`, suites, couverture agrégée, écrire un test. | EN |
| [Exécution des tests](qualite/execution-des-tests.md) | Guide pratique de chaque suite : unitaires, E2E, accessibilité, responsive, contraste, Lighthouse, charge. | FR |
| [Performance](qualite/performance.md) | Leviers en place, règles de non-régression, campagne de mesure sur la pile Docker, budgets Lighthouse et k6, résultats, limites de ressources. | FR |
| [Recette manuelle](qualite/recette-manuelle.md) | Liste de contrôle manuelle par fonctionnalité. | FR |

### Contribuer

| Page | Contenu | Langue |
|---|---|---|
| [CONTRIBUTING](../CONTRIBUTING.md) | Flux de branches, conventions de commit et de branche, tests à lancer, règles de la maison, liste de contrôle de pull request. | EN |
| [SECURITY](../SECURITY.md) | Signalement privé des vulnérabilités via les GitHub Security Advisories. | EN |

### Archive

[Archive](archive/README.md) : plans, spécifications d'origine, fiches de fonctionnalités, lots de correctifs et brouillons de tutoriels. Conservés pour la traçabilité, **non maintenus**.

---

## Organisation du dépôt

```text
PVZ-Modding-Tutorial-Web/
├── back-pvzf-modding/          API .NET 10 : API Layer / Domain / Infrastructure / Migrations
├── back-pvzf-modding.Tests/    tests xUnit, rangés par domaine
├── front-pvzf-modding/         application Angular 22 SSR (src/app, src/server.ts, e2e/, scripts/)
├── docker/                     Dockerfiles api/, web-ssr/, nginx/ (+ configuration nginx)
├── compose.yaml                pile de base : postgres, migrate, api, web-ssr, nginx
├── compose.override.yaml       local uniquement : publie nginx sur ${PVZF_HTTP_PORT:-8080}
├── compose.deploy.yaml         staging et prod : images GHCR, labels Caddy, limites mémoire
├── compose.sauvegarde.yaml     prod uniquement : réseau de sauvegarde et variables Backup__*
├── .env*.example               noms des variables par cible (local, staging, prod)
├── .github/                    workflows CI/CD, modèles d'issues et de pull request
├── scripts/                    setup-secrets.sh (secrets GitHub depuis les dotenv)
├── load-tests/                 scénarios k6 (smoke, lecture forum, SignalR)
├── docs/                       cette documentation (assets/, archive/ comprises)
├── test.ps1, test.cmd          lanceur unifié des tests
├── test-e2e.ps1, test-e2e.cmd  raccourci E2E + accessibilité + Lighthouse
├── coverage-summary.ps1        agrégation de la couverture back + front (porte à 85 %)
├── CONTRIBUTING.md             guide de contribution
└── SECURITY.md                 politique de signalement des vulnérabilités
```

---

## Règles de la documentation

- **Aucune valeur secrète**, adresse IP, chemin personnel ni e-mail personnel : on documente des noms de variables et de clés.
- **Aucun émoji** (règle du projet) : badges shields.io, images de [`assets/`](assets/) et diagrammes Mermaid à la place.
- **Une page de référence par sujet** : les autres pages résument en quelques lignes et renvoient vers elle.
- **L'état actuel seulement** : l'historique va dans l'[archive](archive/README.md).
- Les fichiers `MCP.md`, `SAUVEGARDES.md` et `DEVOPS-SECRETS.md` restent à la racine de `docs/` : le code, les modèles `.env` et l'interface d'administration y renvoient par ce chemin.
