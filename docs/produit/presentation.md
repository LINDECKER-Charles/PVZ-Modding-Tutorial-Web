[Documentation](../README.md) › Project Overview

# What is this project?

*For everyone — no technical background needed. ~5 min read.*

---

## In one sentence

This is the website behind **modding.pvzf-almanac.com**: a home for the *Plants vs. Zombies Fusion* (PvZF) modding community, where players learn how to create mods, discuss them with others, and connect with fellow modders — in eight languages.

<p align="center">
  <img src="../assets/screenshots/home-light.png" alt="Home page in light theme" width="560">
  <img src="../assets/screenshots/mobile-home-dark.png" alt="Home page on a phone in dark theme" width="170">
  <img src="../assets/screenshots/mobile-forum-light.png" alt="Forum topic list on a phone in light theme" width="170">
</p>

> [!NOTE]
> "Modding" means modifying a video game — adding new plants, zombies, levels, or mechanics that the original game does not have. *PvZ Fusion* is a fan-made take on Plants vs. Zombies, and this platform teaches people how to build their own creations on top of it.

---

## Who is it for?

| Audience | What they get |
|---|---|
| **Curious players** | Browse tutorials and forum discussions freely — no account needed |
| **Aspiring modders** | A structured, step-by-step curriculum that tracks their progress |
| **Experienced modders** | A place to write tutorials, answer questions, and share knowledge |
| **The community team** | Moderation tools, report handling, a full administration area, and an optional way to connect an AI assistant to help write and review content |

The site runs in two flavors: the **production** site that everyone uses, and a **staging** (test) site where new features are tried out safely before going live. Only production is indexed by search engines; staging and local copies tell crawlers to stay away. In the interface the platform is branded **Fusion Docs**.

---

## The three pillars

Everything on the platform falls into one of three areas: **Learn**, **Discuss**, and **Connect**.

```mermaid
flowchart LR
    V([Visitor or Member])
    V --> L["Learn<br/>Tutorial curriculum:<br/>modules, lessons, progress"]
    V --> D["Discuss<br/>Forum: questions, answers,<br/>reactions, votes"]
    V --> C["Connect<br/>Profiles, friends,<br/>private messages, notifications"]
```

### 1. Learn — the tutorial curriculum

Tutorials are organized like a course:

- **Modules** are chapters (for example, "Getting started with sprites").
- Each module contains **lessons**.
- Each lesson is built from **content blocks**: formatted text, code samples, videos, images, image galleries, before/after comparison sliders, and highlighted tips or warnings.

Members can mark lessons as *seen* or *done*, and the curriculum shows their progress at a glance. Tutorials are written by trusted community members (the **MODDEUR** role — French for "modder"), and every lesson keeps a version history, so a mistaken edit can always be rolled back. Authors can keep a lesson as a **private draft** until it is ready to publish.

<p align="center"><img src="../assets/screenshots/lesson-dark.png" alt="A lesson in dark theme, with its table of contents and content blocks" width="720"></p>

### 2. Discuss — the forum

The forum is where the community talks:

- Topics can be **tutorials** (sharing knowledge) or **questions** (asking for help).
- Questions can have an **accepted answer**, so future readers immediately see what solved the problem.
- Readers can react, vote, and reply in threaded conversations.
- Topics can be saved as **private drafts**, visible only to their author and to administrators, until the author publishes them.
- Topics are written in a single language, and translated versions of the same topic are linked together so each language community sees content it can read.

<p align="center"><img src="../assets/screenshots/forum-topic-light.png" alt="Comments of a forum question, the accepted answer marked as Solution" width="720"></p>

### 3. Connect — the social layer

- Personal **profiles** with avatars and a public/private switch.
- **Friend requests** and **1:1 private messaging** with picture attachments.
- **Real-time notifications**: when someone replies to you, votes on your topic, or messages you, a notification appears instantly — no page refresh needed. If you are offline, it waits for you.

---

## What makes it special

> [!TIP]
> These are the platform's standout traits — useful talking points when presenting the project.

- **Eight languages.** The entire interface and the content system support Chinese (Simplified), English, Spanish, French, Vietnamese, Japanese, Korean, and Ukrainian. The site detects your language automatically and every page address includes it (for example `/fr/...` or `/ja/...`).
- **Real moderation, built in.** A dedicated moderator role can hide problematic content (without destroying conversation threads), freeze accounts with a recorded reason, and work through a queue of community reports. Every moderation and admin action is written to a permanent audit log.
- **Real-time by default.** Notifications, private messages, and online/offline presence are pushed live to your browser.
- **Safe by design.** Accounts require email verification; deleted forum content keeps the discussion structure intact; uploaded images are cleaned and re-encoded; private message photos are never publicly accessible.
- **Optional donations.** Supporters can donate through Stripe (a widely used, secure payment provider). Donors get a supporter status; the platform never sees or stores card numbers.
- **Fast and discoverable.** Public pages are pre-rendered on the server, so they load quickly and search engines can index them properly in every language: per-language sitemaps, correct HTTP status codes (a missing page really answers "not found"), and indexing enabled on the production site only. See [SEO](../domaines/seo.md).
- **Real emails.** Verification, password and contact-form emails go out through a configured SMTP mailbox with a configurable sender. See [Emails](../domaines/e-mails.md).
- **Accessible in both themes.** The light and dark themes are checked against WCAG 2.2 AA contrast requirements.
- **AI-assisted administration (optional).** Administrators can connect an AI assistant (Claude Code or any MCP-compatible client) with a revocable, expiring access token limited to chosen permissions ("scopes"). The AI acts as that administrator, and whatever it creates stays a private draft until a human publishes it. Off by default. See [MCP](../MCP.md).
- **Encrypted off-site backups.** Uploaded media and on-demand snapshots are encrypted and copied to an external storage bucket; the Super Admin has a dedicated "Backups" tab. See [Backups](../SAUVEGARDES.md).

---

## Who can do what (at a glance)

| Role | In plain terms |
|---|---|
| **Visitor** | Anyone browsing without an account — can read everything public |
| **Member (USER)** | A registered, verified account — can post, message, and donate |
| **MODDEUR** | A trusted contributor — can also write tutorial modules and lessons |
| **Moderator (MODERATEUR)** | Keeps the community healthy — hides content, freezes accounts, handles reports |
| **Admin** | Runs the platform — user management, statistics, storage, audit logs, AI connections (MCP) |
| **Super Admin** | Everything an Admin can do, plus acting on admins and managing backups |

A simple safety rule applies throughout: **you can only act on people ranked below you**. An admin cannot freeze another admin; only a super admin can.

For the full tour of each role's abilities, see the [Features](fonctionnalites.md) page.

---

## Where to go next

| If you are… | Read |
|---|---|
| A product owner or community manager | [Features](fonctionnalites.md), then the [FAQ](faq.md) |
| Unsure what a term means | [Glossary](glossaire.md) |
| A developer joining the project | [Getting Started](../demarrage/installation.md), then [Backend](../architecture/backend.md) and [Frontend](../architecture/frontend.md) |

---

[Documentation](../README.md) · Next: [Features](fonctionnalites.md) · See also: [FAQ](faq.md)
