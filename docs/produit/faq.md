[Documentation Hub](../README.md) › FAQ

# Frequently Asked Questions

*For everyone — first section is non-technical, second is for developers. ~6 min read.*

---

## For everyone

### What is PvZ Fusion modding?

*Plants vs. Zombies Fusion* (PvZF) is a fan-made take on the classic Plants vs. Zombies game. "Modding" means modifying it — creating new plants, zombies, levels, or mechanics. This platform teaches people how, through a structured tutorial curriculum and a community forum. See the [Overview](presentation.md) for the big picture.

### Do I need an account?

No — all published tutorials and forum discussions are readable without an account. You need a free account (with a verified email address) to post on the forum, track your learning progress, add friends, send private messages, or donate. See [Features](fonctionnalites.md) for the full role-by-role breakdown.

### Which languages are supported?

Eight: Chinese (Simplified), English, Spanish, French, Vietnamese, Japanese, Korean, and Ukrainian. The site detects your language automatically, and every page address carries the language (e.g. `/fr/...`). Forum topics and tutorials are written in one language each, with translated versions linked together. See [i18n](../domaines/i18n.md).

### Is it free?

Yes, entirely. Donations exist but are optional — they support the project and grant a "supporter" status. Payments go through Stripe, a major payment provider; the platform never sees or stores card numbers.

### How is content moderated?

Members can report any topic, comment, or private message. Moderators triage these reports and can hide ("mask") content with a recorded reason, or temporarily freeze accounts. Hiding content preserves the surrounding conversation, actions are reversible, and everything is written to a permanent audit log. Moderators can only act on users ranked below them.

### How do donations work?

You pick an amount (within set limits) and pay through Stripe's secure checkout page. Once Stripe confirms the payment, your account gains supporter status. You can view your donation history and manage billing details through a self-service portal at any time.

### Can anyone write tutorials?

No — tutorial authoring is reserved for trusted contributors holding the **MODDEUR** role, granted by the team. Anyone can share knowledge on the forum, though: "tutorial"-type topics are open to all members.

---

## For developers

### Where do I start?

Read the repository [README](../../README.md) (the technical source of truth), then [Getting Started](../demarrage/installation.md) for setup. For architecture, see [Backend](../architecture/backend.md), [Frontend](../architecture/frontend.md), and [Data Model](../architecture/modele-de-donnees.md). The repo also ships a knowledge graph: `graphify query "<question>"` answers codebase questions from `graphify-out/`.

### How do I run it locally?

You need the .NET 10 SDK, Node.js 22.22+ or 24.15+ (Angular 22 requirement), and a local PostgreSQL — or only Docker, see the Docker quick path in [Getting Started](../demarrage/installation.md). Configure `back-pvzf-modding/appsettings.Development.json` from the template (key names in [Configuration](../demarrage/configuration.md)), run `dotnet ef database update`, then `dotnet run` for the API (`:5050`) and `npm start` for the frontend (`:4200`). Full steps in [Getting Started](../demarrage/installation.md).

> [!TIP]
> On Windows, the default environment resolves to Production — set `ASPNETCORE_ENVIRONMENT=Development` to target the dev database. If `bin/Debug` is locked by a running instance, build in Release.

### Where are the tests and how do I run them?

A unified runner sits at the repository root: `.\test.ps1` (unit + lint + coverage by default, `-All` for everything: E2E, a11y, contrast, responsive, Lighthouse, k6 load). Backend tests are xUnit in `back-pvzf-modding.Tests/`; frontend tests are Karma/Jasmine. CI enforces a fail-closed 85% coverage gate. See [Testing](../qualite/tests.md).

### Why is the frontend zoneless?

Angular runs here without zone.js: change detection is driven entirely by **signals**, which is faster and more predictable than zone-based patching. The practical rule: every component is signal-first and `OnPush`, and async results must land in signals — never mutate a plain field from a callback and expect the view to update. See [Frontend](../architecture/frontend.md).

### Why no emoji in the UI?

A strict project rule (see [Conventions](../../CONTRIBUTING.md)): emoji render inconsistently across platforms, ignore the theme, and bypass i18n. Instead, the UI uses inline SVG icons with `stroke="currentColor"` (theme-aware) or typed PvZ sprites via `<app-pvzf-sprite>`. This is checked in code review.

### How do I add a language?

The supported-language list exists on **both sides** and must stay in sync: the backend registry (`SupportedLanguages`) and the frontend translation catalogs. You also need a full JSON UI catalog for the new language and an `hreflang` entry. The admin i18n diagnostic tool helps spot gaps. Details in [i18n](../domaines/i18n.md).

### How does deployment work?

GitHub Actions: pushing `dev` runs the unit tests and the coverage gate, builds the Docker images once and deploys them to staging; merging `test` into `main` promotes the same images to production (no rebuild). Both land as a Docker Compose stack on the shared infra-vps platform (Caddy edge), with EF migrations applied by a one-shot `migrate` service before the API starts. Secrets live only in GitHub Actions secrets (the dotenv of each environment). See [CI/CD](../exploitation/ci-cd.md) and [Deployment](../exploitation/deploiement.md).

### Where is the API documented?

Swagger and Scalar are exposed by the backend in development. A curated reference lives at [API Reference](../architecture/reference-api.md) — roughly 144 endpoints across 28 controllers.

---

[Documentation Hub](../README.md) · See also: [Overview](presentation.md) · [Glossary](glossaire.md)
