# Documentation Hub

*Everything about PVZ-Modding-Tutorial-Web, for every profile — from community members to backend engineers.*

This wiki is split into focused pages so you only read what you need. Pages are tagged by audience and include an estimated reading time. If you are new here, pick a reading path below.

---

## Reading paths

### I am not a developer

You want to understand what the platform is and what it offers.

1. [Project Overview](produit/presentation.md) — what this is, in plain language
2. [Feature Tour](produit/fonctionnalites.md) — what each kind of user can do
3. [FAQ](produit/faq.md) — common questions, answered briefly
4. [Glossary](produit/glossaire.md) — every term explained without jargon

### I am a new developer on the project

1. [Getting Started](demarrage/installation.md) — set up and run the stack step by step
2. [Configuration Reference](demarrage/configuration.md) — every config key, by name
3. [Conventions & Contribution Guide](../CONTRIBUTING.md) — the rules of the house
4. [Testing Handbook](qualite/tests.md) — the unified runner and every suite

### I work on the backend

1. [Backend Architecture](architecture/backend.md) — layers, pipeline, auth, services
2. [Data Model](architecture/modele-de-donnees.md) — entities, relations, migrations
3. [API Reference](architecture/reference-api.md) — conventions and endpoint map
4. [Security Architecture](architecture/securite.md) — the full defense-in-depth picture

### I work on the frontend

1. [Frontend Architecture](architecture/frontend.md) — zoneless, signals, SSR, routing
2. [Design System](architecture/design-system.md) — theming, icons, motion, accessibility
3. [Internationalization](domaines/i18n.md) — 8 languages, catalogs, content language

### I deploy or operate the platform

1. [CI/CD Pipelines](exploitation/ci-cd.md) — workflows, gates, secrets (names only)
2. [Deployment & Infrastructure](exploitation/deploiement.md) — Docker Compose stack, infra-vps edge, ops
3. [Security Architecture](architecture/securite.md) — CSP, headers, rate limiting

---

## All pages

| Page | What it covers | Audience | Time |
|---|---|---|---|
| [Project Overview](produit/presentation.md) | The platform in plain language: Learn / Discuss / Connect | Everyone | ~5 min |
| [Feature Tour](produit/fonctionnalites.md) | Capabilities role by role, with technical notes folded away | Everyone | ~10 min |
| [FAQ](produit/faq.md) | Quick answers for users and developers | Everyone | ~5 min |
| [Glossary](produit/glossaire.md) | Product, technical and project-specific terms | Everyone | ~5 min |
| [Getting Started](demarrage/installation.md) | Zero-to-running local setup with checkpoints | Developers | ~15 min |
| [Configuration Reference](demarrage/configuration.md) | Config keys, environments, ports (no secret values) | Developers | ~8 min |
| [Testing Handbook](qualite/tests.md) | Unified runner, all suites, coverage gate, CI vs local | Developers | ~12 min |
| [Conventions & Contribution](../CONTRIBUTING.md) | Code style, no-emoji rule, git workflow, PR checklist | Developers | ~8 min |
| [Backend Architecture](architecture/backend.md) | Clean architecture, middleware, auth, services, SignalR, Stripe | Backend devs | ~15 min |
| [API Reference](architecture/reference-api.md) | API conventions and per-area endpoint map | Backend devs | ~10 min |
| [Data Model](architecture/modele-de-donnees.md) | Per-aggregate ER diagrams, entities, migrations | Backend devs | ~15 min |
| [Frontend Architecture](architecture/frontend.md) | Zoneless signals, SSR server, routing, stores, interceptor | Frontend devs | ~15 min |
| [Design System](architecture/design-system.md) | Tokens, dark mode, iconography, images, motion, a11y | Frontend devs, designers | ~10 min |
| [Internationalization](domaines/i18n.md) | Language resolution, catalogs, content language, how-tos | Devs, translators | ~10 min |
| [CI/CD Pipelines](exploitation/ci-cd.md) | Workflows, quality gates, infra automation, secrets table | Ops, devs | ~10 min |
| [Deployment & Infrastructure](exploitation/deploiement.md) | Docker Compose stack, infra-vps edge, overlays, manual operations | Ops | ~10 min |
| [Security Architecture](architecture/securite.md) | Transport, CSP, auth, rate limiting, audit, limitations | Ops, devs | ~12 min |

---

## How the documentation maps to the system

```mermaid
flowchart LR
    OV["Overview<br/>Features / FAQ / Glossary"] --- HUB((Hub))
    HUB --> FE["Frontend<br/>+ Design System<br/>+ i18n"]
    HUB --> BE["Backend<br/>+ API Reference<br/>+ Data Model"]
    HUB --> DEV["Getting Started<br/>+ Configuration<br/>+ Testing<br/>+ Conventions"]
    HUB --> OPS["CI/CD<br/>+ Deployment<br/>+ Security"]
```

> [!NOTE]
> The root [README](../README.md) gives the condensed, single-page view of the whole system. This wiki is the detailed, audience-targeted version. The French documents elsewhere in `docs/` are internal working notes (plans, feature specs); this wiki is the maintained reference.

> [!IMPORTANT]
> Documentation policy: no secret values anywhere (configuration is documented by key name only), and no emoji (project-wide rule — see [Conventions](../CONTRIBUTING.md)).
