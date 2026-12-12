# Security policy

Fusion Docs hosts user accounts, private messages and an administration back-office. Reports that help keep them safe are very welcome.

## Reporting a vulnerability

**Do not open a public issue, pull request or discussion for a security problem.**

Report it privately through GitHub Security Advisories:

1. Open the repository's [**Security** tab](https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web/security).
2. Choose **Report a vulnerability** ([direct link](https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web/security/advisories/new)).
3. Describe the issue: affected component (API, SSR front, MCP endpoint, Docker stack…), steps to reproduce, impact, and a suggested fix if you have one.

The report stays visible only to you and the maintainers. English and French are both fine.

## What to expect

| Step | Target |
|---|---|
| Acknowledgement | within 5 working days |
| First assessment (confirmed or not, severity) | within 10 working days |
| Fix or mitigation | depends on severity; critical issues first |
| Disclosure | coordinated with you, through a published advisory once a fix is deployed; credit given unless you prefer otherwise |

This is a volunteer, community project: there is no bug bounty.

## Scope

In scope:

- The application in this repository: ASP.NET Core API (`back-pvzf-modding/`), Angular SSR front (`front-pvzf-modding/`), the MCP endpoint (`/api/mcp`), and the Docker Compose stack (`compose*.yaml`, `docker/`).
- The public deployment at `https://modding.pvzf-almanac.com`, within the rules below.

Out of scope:

- The shared hosting platform (edge proxy, observability, host backups), which lives in a separate repository.
- Plants vs. Zombies Fusion itself and third-party mods.
- Reports from automated scanners without a demonstrated impact, missing best-practice headers without an exploit, and social engineering.

## Rules for testing

- Use your own accounts. Never access, modify or delete data that is not yours.
- No denial of service, load testing or spam against the public site. A local stack (`docker compose up -d --build`, see the [installation guide](docs/demarrage/installation.md)) reproduces the application for heavier testing.
- Stop and report as soon as you reach data or privileges you should not have.

Good-faith research that follows these rules will not lead to any complaint from the maintainers.

## Supported versions

Only the code on `main`, deployed in production, is supported. Fixes land on `dev` and reach production through the regular [release flow](docs/exploitation/ci-cd.md).

## Security design

How the application defends itself (cookies and tokens, CSP with per-request nonce, rate limiting, MCP gateway, draft visibility, audit log, backups): [Security architecture](docs/architecture/securite.md).
