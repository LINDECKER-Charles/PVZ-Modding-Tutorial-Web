[Documentation](../README.md) › FAQ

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

### What is a draft, and who can see it?

A draft is content you have saved but not published yet, for both forum topics and tutorial lessons. It is visible only to its author and to administrators; visitors, other members and search engines never see it. Publishing is an explicit action.

### Can an AI help write content?

Optionally. Administrators can connect an AI assistant (Claude Code or another MCP-compatible client) to the site. The AI acts as the administrator who issued its token, limited to the permissions chosen for that token, and everything it creates remains a private draft until a person publishes it. The feature is off by default. See [MCP](../MCP.md).

### Are my files and the database backed up?

Yes, on production. The database is backed up every night by the shared hosting platform, and uploaded media are archived nightly, encrypted, to an external storage bucket; a Super Admin can also trigger an on-demand snapshot from the "Backups" admin tab. See [Backups](../SAUVEGARDES.md).

### Why does the site not appear in search engines on staging?

By design: only production is indexable. Every other environment answers `noindex` and `robots.txt` disallows everything, so test content never pollutes search results. See [SEO](../domaines/seo.md).

### Do you send emails?

Yes: verification, password and contact-form emails, through an SMTP mailbox. If no mailbox is configured (typical on a local copy) nothing is sent and the application logs it instead of failing. See [Emails](../domaines/e-mails.md).

---

## For developers

### Where do I start?

Read the repository [README](../../README.md) (the technical source of truth), then [Getting Started](../demarrage/installation.md) for setup. For architecture, see [Backend](../architecture/backend.md), [Frontend](../architecture/frontend.md), and [Data Model](../architecture/modele-de-donnees.md). The repo also ships a knowledge graph: `graphify query "<question>"` answers codebase questions from `graphify-out/`.

### How do I run it locally?

Two paths in [Getting Started](../demarrage/installation.md). **Docker only**: `cp .env.example .env` then `docker compose up -d --build`, site on `http://localhost:8080`. **Native** (hot reload, debugging): .NET 10 SDK, Node.js 22.22.3+ / 24.15+ / 26+ (Angular 22 requirement), a local PostgreSQL, a configured `back-pvzf-modding/appsettings.Development.json` (key names in [Configuration](../demarrage/configuration.md)), then `dotnet run` for the API (`:5050`) and `npm start` for the frontend (`:4200`).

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

### Where are the environment variables documented?

Exhaustively in [Environment Variables](../demarrage/variables-environnement.md); the API key tree is in [Configuration](../demarrage/configuration.md). Secret handling for CI is in [DevOps Secrets](../DEVOPS-SECRETS.md).

### How do I try the MCP server locally?

`.env.example` sets `MCP_ENABLED=true`. Start the stack, sign in with an ADMIN or SUPER_ADMIN account, open "Connexions IA (MCP)" in the admin area, create a token and point your MCP client at `http://localhost:8080/api/mcp` with `Authorization: Bearer <token>`. The seeded E2E account is a plain USER, so it cannot create tokens: it must be promoted first. Details in [MCP](../MCP.md).

### Where is the API documented?

In the [API Reference](../architecture/reference-api.md): 152 REST endpoints across 30 controllers, with required roles and rate limits, plus the MCP endpoint. No interactive OpenAPI page is mapped at the moment, although the Swagger and Scalar packages are referenced.

---

[Documentation](../README.md) · See also: [Overview](presentation.md) · [Glossary](glossaire.md)
