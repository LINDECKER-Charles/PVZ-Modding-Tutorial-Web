[Documentation Hub](../README.md) › Glossary

# Glossary

*For everyone — every term explained in plain language. ~5 min read.*

---

Three tables: **product terms** (what users see), **technical terms** (explained for non-technical readers), and **project-specific terms** (jargon unique to this codebase). Alphabetical within each table.

---

## Product terms

| Term | Meaning |
|---|---|
| **Accepted answer** | On a question-type forum topic, the reply the author marks as the solution. Shown prominently so future readers find the fix immediately. |
| **Callout** | A highlighted box inside a lesson — an objective, a tip, or a warning. One of the content block types. |
| **Category** | A forum section grouping related topics (base categories are built into the platform). |
| **Content block** | The building unit of a lesson: markdown text, code, video, callout, image, gallery, or before/after compare slider. A lesson is an ordered list of blocks. |
| **Draft / Published / Archived** | The lifecycle of tutorial content. Drafts are private to authors; published content is public; archived content is retired but kept. |
| **Freeze** | A moderation action that temporarily locks an account, with a recorded reason. The user's previous role is remembered, so unfreezing restores them exactly. |
| **Lesson** | One unit of learning inside a module. Has its own version history and per-user progress. |
| **Masking** | A moderation action that hides a topic, comment, or message from the public — with the moderator's identity and reason recorded. Reversible, and distinct from deletion: the conversation structure stays intact. |
| **Module** | A chapter of the tutorial curriculum, containing an ordered set of lessons. Written in a single language. |
| **Progress** | A member's per-lesson status (*seen* / *done*), rolled up into module progress indicators. |
| **Reaction** | A quick response (like) on a topic or comment. |
| **Report** | A member flagging a topic, comment, or private message for moderators to review. Reports move through open → resolved or rejected. |
| **Supporter** | The status granted to members who have donated through Stripe. |
| **Tag** | A keyword attached to a forum topic for filtering and discovery. |
| **Topic** | A forum thread — either a *tutorial* (sharing knowledge) or a *question* (asking for help). Written in one language. |
| **Translation group** | The link tying together translated versions of the same topic or tutorial across languages, so each community sees the variant it can read. |
| **Vote** | A score given to a topic by members, used for ranking. |

---

## Technical terms (plain-language)

| Term | Meaning |
|---|---|
| **API** | The backend's "service counter": a set of web addresses (~144 here) the frontend calls to read or change data. |
| **Audit log** | A permanent, append-only record of who did what and when — every admin and moderation action lands here. |
| **CI/CD** | Continuous Integration / Continuous Deployment: robots (GitHub Actions here) that automatically test every change and ship it to the servers when it passes. |
| **CSP (Content Security Policy)** | A browser instruction listing exactly which scripts and resources a page may load — a strong defense against injected malicious code. |
| **Hydration** | After the server sends a pre-rendered page (see SSR), the browser "wakes it up" by attaching the interactive application on top — fast first paint, then full interactivity. |
| **JWT (JSON Web Token)** | A signed digital pass proving who you are on each request. Here it lives in an HTTP-only cookie, meaning page scripts can never read or steal it. |
| **Migration** | A versioned, scripted change to the database structure (add a table, a column…). Applied automatically in development and by the deployment pipeline in test/production. |
| **PostgreSQL** | The database storing all platform data: users, topics, lessons, messages, donations. |
| **Rate limiting** | A per-visitor speed limit on sensitive actions (e.g. 10 login attempts per minute) to block brute-force and abuse. |
| **Reverse proxy** | The front door of the servers (Caddy at the edge, then nginx inside the stack, here): it terminates the secure connection and routes traffic to the right internal service (website vs. API). |
| **SEO** | Search Engine Optimization — everything that helps Google & co. find and rank the public pages: pre-rendered content, per-language metadata, sitemap. |
| **SignalR** | The real-time channel between server and browser. It powers instant notifications, live messages, and online/offline presence without page refreshes. |
| **Soft delete** | Marking content as deleted instead of erasing it — the forum keeps thread structure intact, and recovery stays possible. |
| **SSR (Server-Side Rendering)** | The server builds the full HTML of public pages before sending them — pages appear faster and search engines can read them. Private areas (admin, messaging) render in the browser only. |
| **Webhook** | A callback from an external service: Stripe notifies the platform "this payment succeeded" by calling a dedicated, signature-verified address. |

---

## Project-specific terms

| Term | Meaning |
|---|---|
| **BCP-47** | The standard format of the language codes used everywhere here (`en`, `fr`, `zh-Hans`…). |
| **boiler-auth** | A naming remnant of the project's starting template — it survives in file names like `back-boiler-auth.csproj` and `boiler-auth.config.json` (the deployment topology file). |
| **graphify** | A generated knowledge graph of the codebase (`graphify-out/`). Developers query it (`graphify query "..."`) to answer architecture questions without grepping the whole repo. |
| **MODDEUR** | The trusted-contributor role (French for "modder"), rank 2 of 5. The only role displayed publicly on profiles, and the minimum rank required to author tutorials. Related roles: `MODERATEUR` (moderator), `ADMIN`, `SUPER_ADMIN`. |
| **PvZF** | *Plants vs. Zombies Fusion* — the fan-made game this community mods. |
| **pvzf-sprite** | The shared component (`<app-pvzf-sprite>`) that displays PvZ game artwork from a single typed registry. The registry records each image's true size (to avoid layout jumps) and is validated by `npm run check:sprites`. |
| **Reveal (appReveal)** | The scroll-triggered entrance animation directive. It is *fail-open*: if the animation library cannot load, content stays visible instead of staying hidden. |
| **test.ps1 / test.cmd** | The unified test runner at the repository root — one command for unit tests, lint, end-to-end, accessibility, contrast, performance, and load suites. |
| **Zoneless** | The frontend's change-detection mode: no zone.js, updates driven purely by signals. Practical rule: components are signal-first and `OnPush`; async results must land in signals. |

---

> [!NOTE]
> Missing a term? Most product behavior is detailed in [Features](fonctionnalites.md); architecture vocabulary is expanded in [Backend](../architecture/backend.md) and [Frontend](../architecture/frontend.md).

---

[Documentation Hub](../README.md) · See also: [Overview](presentation.md) · [FAQ](faq.md)
