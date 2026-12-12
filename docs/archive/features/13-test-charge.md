# 13 · Tests de charge

> Phase 3 — Tests · Dépend de : [11 Tests unitaires](./11-test-unitaires-coverage.md), [03 Messagerie](./03-messagerie.md), [04 Notifications](./04-notifications.md) · Débloque : —

## Objectif

Identifier les **goulots d'étranglement** sous charge : endpoints REST, requêtes EF Core, et surtout le **temps réel SignalR** (messagerie + notifications).

## État existant

- Backend .NET 10 en couches ; pagination généralisée par le refacto (`PagedResult<T>`).
- SignalR (`NotificationHub`) en production pour notifs (04) et messagerie (03).
- `devops-pvzf-modding/` pour héberger les scénarios CI/charge.

## Dépendances

- **Amont** : features stabilisées (notamment 03/04 pour le temps réel) + tests unitaires verts.
- **Aval** : dernier filet avant prod ; alimente d'éventuels chantiers d'optimisation.

## Étapes principales

1. **Choisir l'outil** : k6 (HTTP + WebSocket, scriptable, CI-friendly) recommandé ; alternatives NBomber (.NET) ou Artillery.
2. **Définir les scénarios** et les SLO (p95 latence, taux d'erreur, débit cible) :
   - Lecture forum/tuto (listes paginées, détail).
   - Écriture (poster question/commentaire, upload image → coût Sharp feature 02).
   - **SignalR** : N connexions simultanées, diffusion de messages/notifications, mesure de la latence de push et de la tenue mémoire.
3. **Profiler sous charge** : repérer les N+1 EF résiduels, requêtes lentes, contention DB, allocation mémoire, saturation du pool de connexions.
4. **Cibler les optimisations** : index manquants, `AsNoTracking`/projection, cache, back-pressure SignalR, dimensionnement.
5. Documenter les résultats (avant/après) et fixer des seuils de non-régression.

## Fichiers impactés

- Nouveau dossier `load-tests/` (scripts k6)
- `devops-pvzf-modding/` (job de charge, environnement dédié)
- Migrations EF (index ajoutés suite au profilage)
- Services backend (optimisations ciblées)

## Points d'attention

- **Environnement représentatif** : tester sur un env iso-prod avec un jeu de données réaliste, jamais en prod.
- **Sharp = CPU** : l'upload (feature 02) peut être un goulot → valider l'approche asynchrone/queue.
- **SignalR** : surveiller mémoire/handles par connexion, comportement à la reconnexion massive, limites du backplane si scale-out (Redis).
- **DB** : le pool de connexions et les requêtes non paginées sont les suspects classiques.
- **Mesurer, ne pas deviner** : profiler avant d'optimiser ; conserver les baselines.

## Critères d'acceptation

- Scénarios de charge exécutables et reproductibles (HTTP + WebSocket).
- SLO définis et atteints (p95, taux d'erreur) sur les parcours clés.
- Goulots identifiés et documentés, optimisations prioritaires listées (avec mesure avant/après).
