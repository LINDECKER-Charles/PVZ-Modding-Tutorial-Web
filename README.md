<p align="center">
  <a href="https://modding.pvzf-almanac.com">
    <img src="docs/assets/banner.png" alt="Fusion Docs: tutorials and community forum for Plants vs. Zombies Fusion modding" width="100%">
  </a>
</p>

<p align="center">
  <a href="https://modding.pvzf-almanac.com"><b>Visit the site</b></a> ·
  <a href="docs/README.md">Documentation</a> ·
  <a href="CONTRIBUTING.md">Contributing</a> ·
  <a href="README.fr.md">Version française</a>
</p>

<p align="center">
  <a href="https://modding.pvzf-almanac.com"><img alt="Site" src="https://img.shields.io/badge/site-modding.pvzf--almanac.com-4A8B2C"></a>
  <a href="https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <img alt="Angular 22" src="https://img.shields.io/badge/Angular-22_SSR-DD0031?logo=angular&logoColor=white">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
  <img alt="PostgreSQL 18" src="https://img.shields.io/badge/PostgreSQL-18-4169E1?logo=postgresql&logoColor=white">
  <img alt="Docker Compose" src="https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white">
  <img alt="8 languages" src="https://img.shields.io/badge/languages-8-FDB827">
  <a href="#license"><img alt="License: to be decided" src="https://img.shields.io/badge/license-to_be_decided-lightgrey"></a>
</p>

**Fusion Docs** is the community hub for modding *Plants vs. Zombies Fusion*: a step-by-step tutorial curriculum written by modders, and a moderated forum to ask, share and show off your plants.
It is free, open to everyone, and available in eight languages, in light and dark themes.

## Features

<table>
  <tr>
    <td width="50%" valign="top">
      <b>Tutorials</b><br>
      Modules and lessons built from rich blocks (Markdown, code, callouts, galleries, before/after), with progress tracking and difficulty levels.<br><br>
      <img src="docs/assets/screenshots/tutorials-light.png" alt="Tutorial curriculum with two modules and their lessons">
    </td>
    <td width="50%" valign="top">
      <b>Forum</b><br>
      Questions and modder-written guides, with categories, tags, votes, reactions and accepted answers, moderated by the community staff.<br><br>
      <img src="docs/assets/screenshots/forum-dark.png" alt="Forum topic list in the dark theme">
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>Lesson editor</b><br>
      Modders compose lessons from a block library, preview them live, keep them as private drafts and publish when ready.<br><br>
      <img src="docs/assets/screenshots/editor-light.png" alt="Lesson editor with the block library and a Markdown block">
    </td>
    <td width="50%" valign="top">
      <b>AI connections (MCP)</b><br>
      Administrators can connect an AI assistant through scoped, expiring tokens; everything it writes stays a draft until a human publishes it.<br><br>
      <img src="docs/assets/screenshots/admin-mcp-dark.png" alt="Administration page listing MCP access tokens">
    </td>
  </tr>
</table>

Also: profiles and friends, private messages and real-time notifications, reporting and moderation, admin analytics, Stripe donations, full-text search, per-language SEO, encrypted off-site backups. Tour by role: [features](docs/produit/fonctionnalites.md).

## Architecture

```mermaid
flowchart LR
    U["Browser"] -- "HTTPS" --> C["Caddy edge<br/>(shared VPS)"]
    C --> N["nginx<br/>path routing"]
    N -- "/" --> S["web-ssr<br/>Angular 22 SSR"]
    N -- "/api, /uploads, /api/mcp" --> A["api<br/>ASP.NET Core .NET 10"]
    N -- "/api/hubs" --> H["SignalR hubs<br/>(in api)"]
    S -- "API calls during SSR" --> A
    A --> P[("PostgreSQL 18")]
    A --> SMTP["SMTP"]
    A <--> ST["Stripe"]
    A -- "encrypted archives" --> O["Object storage"]
```

One Docker Compose stack per environment (`postgres`, one-shot `migrate`, `api`, `web-ssr`, `nginx`); images are built once and promoted from staging to production without a rebuild. Details: [backend](docs/architecture/backend.md), [frontend](docs/architecture/frontend.md), [deployment](docs/exploitation/deploiement.md).

## Quick start

Requires Docker with the Compose plugin.

```bash
git clone https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web.git && cd PVZ-Modding-Tutorial-Web
cp .env.example .env
docker compose up -d --build
```

Open <http://localhost:8080>. The local configuration applies the database migrations and seeds a verified test account on first start. Native setup with hot reload (.NET 10, Node, PostgreSQL): [installation guide](docs/demarrage/installation.md).

## Documentation

| Topic | Read |
|---|---|
| Discover the project | [Overview](docs/produit/presentation.md) · [Features](docs/produit/fonctionnalites.md) · [FAQ](docs/produit/faq.md) · [Glossary](docs/produit/glossaire.md) |
| Run it locally | [Installation](docs/demarrage/installation.md) · [Configuration](docs/demarrage/configuration.md) · [Environment variables](docs/demarrage/variables-environnement.md) |
| Architecture | [Backend](docs/architecture/backend.md) · [Frontend](docs/architecture/frontend.md) · [Design system](docs/architecture/design-system.md) · [Data model](docs/architecture/modele-de-donnees.md) · [API](docs/architecture/reference-api.md) · [Security](docs/architecture/securite.md) |
| Features in depth | [i18n](docs/domaines/i18n.md) · [SEO](docs/domaines/seo.md) · [E-mails](docs/domaines/e-mails.md) · [Payments](docs/domaines/paiements.md) · [MCP server](docs/MCP.md) |
| Operations | [Deployment](docs/exploitation/deploiement.md) · [CI/CD](docs/exploitation/ci-cd.md) · [Secrets](docs/DEVOPS-SECRETS.md) · [Backups](docs/SAUVEGARDES.md) |
| Quality | [Testing](docs/qualite/tests.md) · [Running the tests](docs/qualite/execution-des-tests.md) · [Performance](docs/qualite/performance.md) |

Full index: [docs/README.md](docs/README.md). Some pages are written in French, the maintainers' working language.

## Contributing

Bug reports, ideas and pull requests are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) first: branches `type/short-description`, commits `type(scope): description` in French, `.\test.ps1` green before pushing, and a strict zero-emoji rule. Security problems go through [SECURITY.md](SECURITY.md), never through public issues.

## License

The license has **not been chosen yet**: until a `LICENSE` file is added, all rights are reserved by the authors.

Fusion Docs is a fan project, not affiliated with PopCap Games or Electronic Arts. *Plants vs. Zombies* belongs to its respective owners.
