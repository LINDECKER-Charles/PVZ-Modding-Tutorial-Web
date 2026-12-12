<p align="center">
  <a href="https://modding.pvzf-almanac.com">
    <img src="docs/assets/banner.png" alt="Fusion Docs : tutoriels et forum communautaire de modding pour Plants vs. Zombies Fusion" width="100%">
  </a>
</p>

<p align="center">
  <a href="https://modding.pvzf-almanac.com"><b>Visiter le site</b></a> ·
  <a href="docs/README.md">Documentation</a> ·
  <a href="CONTRIBUTING.md">Contribuer</a> ·
  <a href="README.md">English version</a>
</p>

<p align="center">
  <a href="https://modding.pvzf-almanac.com"><img alt="Site" src="https://img.shields.io/badge/site-modding.pvzf--almanac.com-4A8B2C"></a>
  <a href="https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <img alt="Angular 22" src="https://img.shields.io/badge/Angular-22_SSR-DD0031?logo=angular&logoColor=white">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
  <img alt="PostgreSQL 18" src="https://img.shields.io/badge/PostgreSQL-18-4169E1?logo=postgresql&logoColor=white">
  <img alt="Docker Compose" src="https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white">
  <img alt="8 langues" src="https://img.shields.io/badge/langues-8-FDB827">
  <a href="#licence"><img alt="Licence : à décider" src="https://img.shields.io/badge/licence-%C3%A0_d%C3%A9cider-lightgrey"></a>
</p>

**Fusion Docs** est le point de ralliement des moddeurs de *Plants vs. Zombies Fusion* : un cursus de tutoriels pas à pas écrit par des moddeurs, et un forum modéré pour poser ses questions, partager et montrer ses plantes.
Gratuit, ouvert à tous, disponible en huit langues, en thème clair comme sombre.

## Fonctionnalités

<table>
  <tr>
    <td width="50%" valign="top">
      <b>Tutoriels</b><br>
      Modules et leçons composés de blocs riches (Markdown, code, encadrés, galeries, avant/après), avec suivi de progression et niveaux de difficulté.<br><br>
      <img src="docs/assets/screenshots/tutorials-light.png" alt="Cursus de tutoriels avec deux modules et leurs leçons">
    </td>
    <td width="50%" valign="top">
      <b>Forum</b><br>
      Questions et guides de moddeurs, avec catégories, étiquettes, votes, réactions et réponses acceptées, modéré par l'équipe de la communauté.<br><br>
      <img src="docs/assets/screenshots/forum-dark.png" alt="Liste des sujets du forum en thème sombre">
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>Éditeur de leçons</b><br>
      Les moddeurs assemblent leurs leçons depuis une bibliothèque de blocs, les prévisualisent en direct, les gardent en brouillon privé et les publient quand elles sont prêtes.<br><br>
      <img src="docs/assets/screenshots/editor-light.png" alt="Éditeur de leçon avec la bibliothèque de blocs et un bloc Markdown">
    </td>
    <td width="50%" valign="top">
      <b>Connexions IA (MCP)</b><br>
      Les administrateurs peuvent connecter un assistant IA par des jetons limités et expirants ; tout ce qu'il écrit reste un brouillon jusqu'à publication par un humain.<br><br>
      <img src="docs/assets/screenshots/admin-mcp-dark.png" alt="Page d'administration listant les jetons d'accès MCP">
    </td>
  </tr>
</table>

Et aussi : profils et amis, messages privés et notifications en temps réel, signalement et modération, statistiques d'administration, dons Stripe, recherche plein texte, SEO par langue, sauvegardes chiffrées hors site. Tour par rôle : [fonctionnalités](docs/produit/fonctionnalites.md).

## Architecture

```mermaid
flowchart LR
    U["Navigateur"] -- "HTTPS" --> C["Edge Caddy<br/>(VPS partagé)"]
    C --> N["nginx<br/>routage par chemin"]
    N -- "/" --> S["web-ssr<br/>Angular 22 SSR"]
    N -- "/api, /uploads, /api/mcp" --> A["api<br/>ASP.NET Core .NET 10"]
    N -- "/api/hubs" --> H["Hubs SignalR<br/>(dans api)"]
    S -- "appels API pendant le SSR" --> A
    A --> P[("PostgreSQL 18")]
    A --> SMTP["SMTP"]
    A <--> ST["Stripe"]
    A -- "archives chiffrées" --> O["Stockage objet"]
```

Une pile Docker Compose par environnement (`postgres`, `migrate` à usage unique, `api`, `web-ssr`, `nginx`) ; les images sont construites une seule fois puis promues du staging à la production sans reconstruction. Détails : [backend](docs/architecture/backend.md), [frontend](docs/architecture/frontend.md), [déploiement](docs/exploitation/deploiement.md).

## Démarrage rapide

Prérequis : Docker avec le plugin Compose.

```bash
git clone https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web.git && cd PVZ-Modding-Tutorial-Web
cp .env.example .env
docker compose up -d --build
```

Ouvrir <http://localhost:8080>. La configuration locale applique les migrations et sème un compte de test vérifié au premier démarrage. Installation native avec rechargement à chaud (.NET 10, Node, PostgreSQL) : [guide d'installation](docs/demarrage/installation.md).

## Documentation

| Sujet | Lire |
|---|---|
| Découvrir le projet | [Présentation](docs/produit/presentation.md) · [Fonctionnalités](docs/produit/fonctionnalites.md) · [FAQ](docs/produit/faq.md) · [Glossaire](docs/produit/glossaire.md) |
| Lancer en local | [Installation](docs/demarrage/installation.md) · [Configuration](docs/demarrage/configuration.md) · [Variables d'environnement](docs/demarrage/variables-environnement.md) |
| Architecture | [Backend](docs/architecture/backend.md) · [Frontend](docs/architecture/frontend.md) · [Design system](docs/architecture/design-system.md) · [Modèle de données](docs/architecture/modele-de-donnees.md) · [API](docs/architecture/reference-api.md) · [Sécurité](docs/architecture/securite.md) |
| Domaines | [i18n](docs/domaines/i18n.md) · [SEO](docs/domaines/seo.md) · [E-mails](docs/domaines/e-mails.md) · [Paiements](docs/domaines/paiements.md) · [Serveur MCP](docs/MCP.md) |
| Exploitation | [Déploiement](docs/exploitation/deploiement.md) · [CI/CD](docs/exploitation/ci-cd.md) · [Secrets](docs/DEVOPS-SECRETS.md) · [Sauvegardes](docs/SAUVEGARDES.md) |
| Qualité | [Tests](docs/qualite/tests.md) · [Exécution des tests](docs/qualite/execution-des-tests.md) · [Performance](docs/qualite/performance.md) |

Index complet : [docs/README.md](docs/README.md). Certaines pages sont en anglais.

## Contribuer

Signalements, idées et pull requests sont les bienvenus. Lire d'abord [CONTRIBUTING.md](CONTRIBUTING.md) : branches `type/description-courte`, commits `type(scope): description` en français, `.\test.ps1` au vert avant de pousser, et règle stricte du zéro émoji. Les failles de sécurité passent par [SECURITY.md](SECURITY.md), jamais par une issue publique.

## Licence

La licence **n'est pas encore choisie** : tant qu'aucun fichier `LICENSE` n'est ajouté, tous les droits sont réservés aux auteurs.

Fusion Docs est un projet de fans, sans lien avec PopCap Games ni Electronic Arts. *Plants vs. Zombies* appartient à ses propriétaires respectifs.
