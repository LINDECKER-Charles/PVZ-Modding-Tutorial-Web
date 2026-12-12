# front-pvzf-modding

Angular 22 front of [Fusion Docs](../README.md): standalone and zoneless, signal-first components, server-side rendering through Express (`src/server.ts`), 8 languages with ngx-translate, PvZ-themed design system with light and dark themes.

## Run

```powershell
npm install
npm start                # dev server on http://localhost:4200, API expected on http://localhost:5050
npm run build:docker     # bundle used by the Docker image (public origin resolved at runtime)
```

## Useful scripts

| Command | Purpose |
|---|---|
| `npm test` | Karma and Jasmine unit tests |
| `npm run lint:eslint`, `npm run lint:quotes` | Linting |
| `npm run check:sprites` | Sprite registry against the files on disk |
| `npm run assets:images` | Regenerate the committed WebP and AVIF derivatives |
| `npm run test:lighthouse` | Lighthouse CI budgets ([performance](../docs/qualite/performance.md)) |

Playwright suites live in `e2e/` and are driven by the root runner (`..\test.ps1`, `..\test-e2e.ps1`).

## Documentation

- [Frontend architecture](../docs/architecture/frontend.md): routing, render modes, SSR server, interceptors, stores
- [Design system](../docs/architecture/design-system.md): tokens, contrast, iconography, `app-select`
- [Internationalization](../docs/domaines/i18n.md) and [SEO](../docs/domaines/seo.md)
