## Summary

<!-- What does this change, and why? Link the issue: "Closes #123". -->

## Type of change

- [ ] `feat` new feature
- [ ] `fix` bug fix
- [ ] `docs` documentation only
- [ ] `refactor` / `perf` / `test` / `build` / `ci` / `chore`

## How it was tested

<!-- Commands run and their result, manual checks, screenshots (light and dark theme for UI changes). -->

## Checklist

See [CONTRIBUTING.md](https://github.com/LINDECKER-Charles/PVZ-Modding-Tutorial-Web/blob/main/CONTRIBUTING.md) for the details of each item.

- [ ] Branch `type/short-description` off `dev`; commits follow `type(scope): description` in French, without emoji
- [ ] Backend: clean-architecture boundaries respected; services behind interfaces; async and `CancellationToken` on I/O paths
- [ ] Frontend: standalone, signal-first, `OnPush`; no plain-field mutation in async callbacks; SSR-safe browser API usage
- [ ] **No emoji introduced anywhere**; icons are inline SVG (`currentColor`) or registered PvZ sprites; icon text goes through i18n
- [ ] New or changed UI strings exist in all 8 catalogs (`public/assets/i18n/*.json`)
- [ ] Animations fail open; `prefers-reduced-motion` honored
- [ ] User-facing data: soft delete preserved, drafts stay private, mutating and admin actions audit-logged
- [ ] Unit tests added or updated; E2E journey added if a user-visible flow changed
- [ ] `.\test.ps1 -CoverageThreshold 85` green locally
- [ ] `npm run lint:eslint`, `lint:quotes` and, if sprites changed, `check:sprites` pass
- [ ] Documentation updated if behavior, API, configuration or conventions changed
- [ ] No secrets in code, configuration, tests or docs
