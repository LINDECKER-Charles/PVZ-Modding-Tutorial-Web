[Documentation](../README.md) › Performance

# Performance

*Pour les développeurs front et back et les opérateurs. Environ 6 min de lecture.*

Ce que la plateforme fait pour rester rapide, comment on le mesure, et où se trouvent les budgets. Cette page est la page de référence du sujet : les autres pages y renvoient.

- [Leviers en place](#leviers-en-place)
- [Mesurer](#mesurer)
- [Budgets et seuils](#budgets-et-seuils)
- [Limites de ressources en production](#limites-de-ressources-en-production)
- [Évolutions en cours](#évolutions-en-cours)

---

## Leviers en place

```mermaid
flowchart LR
    V["Visiteur"] --> E["Edge Caddy<br/>TLS"]
    E --> N["nginx<br/>routage par chemin"]
    N -- "/" --> S["web-ssr<br/>SSR à la demande<br/>compression"]
    N -- "/api, /uploads" --> A["api<br/>Kestrel"]
    S -- "appels internes pendant le rendu" --> A
    S -. "état de transfert<br/>(pas de double appel)" .-> V
```

| Couche | Levier | Où |
|---|---|---|
| Rendu | SSR à la demande des pages publiques ; pages privées rendues côté client. | `front-pvzf-modding/src/app/app.routes.server.ts` |
| Rendu | Cache de transfert HTTP : les appels faits pendant le SSR ne sont pas rejoués par le navigateur ; clés gardées sur l'origine publique. | `app.config.ts`, [Frontend](../architecture/frontend.md) |
| Réseau | Compression des réponses SSR (`compression`). | `front-pvzf-modding/src/server.ts` |
| Front | Application sans zone (zoneless), composants signal-first en `OnPush`, routes chargées à la demande. | [Frontend](../architecture/frontend.md) |
| Front | GSAP chargé paresseusement ; les animations « reveal » échouent ouvertes (contenu visible si GSAP ne charge pas). | [Design system](../architecture/design-system.md) |
| Images statiques | Dérivés WebP (q80) et AVIF (q50, effort 7, 4:2:0) à paliers de largeur, générés à la main et committés ; `srcset`/`sizes` et dimensions intrinsèques contre le CLS. | `npm run assets:images` (`scripts/generate-image-derivatives.mjs`) |
| Images uploadées | Conversion WebP côté API et vignettes d'avatar à la demande avec cache HTTP conditionnel. | [Backend](../architecture/backend.md) |
| Polices | Préchargement des polices critiques. | `src/index.html` |
| API | Rate limiting par endpoint (protège aussi la capacité). | [Sécurité](../architecture/securite.md) |

## Mesurer

| Outil | Commande | Cible | Détail |
|---|---|---|---|
| Lighthouse CI | `.\test.ps1 -Lighthouse` ou `npm run test:lighthouse` (dans `front-pvzf-modding/`) | build `lighthouse` (optimisations de production, API locale) servi en SSR sur `:4000`, pages `/en`, `/en/about`, `/en/forum`, `/en/tutorial`, 3 passages | configuration : `front-pvzf-modding/.lighthouserc.json` ; rapports dans `front-pvzf-modding/.lighthouseci/` |
| k6 | `.\test.ps1 -Load`, ou `k6 run load-tests/<scénario>.js` | API (défaut `http://localhost:5050`, `BASE_URL` pour une autre cible non productive) | scénarios `smoke`, `forum-read`, `signalr-notifications` : [`load-tests/README.md`](../../load-tests/README.md) |
| Mémoire des conteneurs | requête Prometheus d'infra-vps sur `container_memory_working_set_bytes` | piles `pvzf-modding-staging` / `pvzf-modding-prod` | voir l'en-tête de `compose.deploy.yaml` |

Exécution détaillée des suites : [Exécution des tests](execution-des-tests.md) et [Testing handbook](tests.md).

## Budgets et seuils

| Mesure | Seuil | Niveau |
|---|---|---|
| Lighthouse performance | ≥ 0,90 | avertissement (le serveur mesuré n'est pas la pile de production) |
| Lighthouse accessibilité | ≥ 0,90 | erreur |
| Lighthouse bonnes pratiques | ≥ 0,90 | erreur |
| Lighthouse SEO | ≥ 0,95 | erreur |
| k6 | SLO définis dans `load-tests/lib/config.js` | une ligne `THRESHOLD ... breached` et un code de sortie non nul signalent un SLO manqué |

## Limites de ressources en production

Posées par `compose.deploy.yaml` (valeurs de départ, à recaler à environ deux fois le pic observé sur une semaine) :

| Service | Mémoire | PID |
|---|---|---|
| postgres | 512 Mo | 256 |
| migrate | 384 Mo | 128 |
| api | 768 Mo | 256 |
| web-ssr | 512 Mo (tas Node plafonné à 384 Mo par `NODE_OPTIONS`) | 128 |
| nginx | 128 Mo | 128 |

## Évolutions en cours

Un chantier performance et Lighthouse est en cours sur une branche séparée. Cette section sera complétée à sa fusion (nouveaux budgets, mesures avant/après, réglages de cache).

Dernière vérification : commit `cee2b8b`.

---

[Documentation](../README.md) · [Tests](tests.md) · [Frontend](../architecture/frontend.md) · [Déploiement](../exploitation/deploiement.md)
