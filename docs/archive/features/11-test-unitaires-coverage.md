# 11 · Tests unitaires — 85% de couverture (back + front)

> Phase 3 — Tests · Dépend de : **toutes les features** + [10 i18n](./10-preprod-check-i18n.md) · Débloque : [12 E2E](./12-test-accessibilite-e2e-lighthouse.md), [13 Charge](./13-test-charge.md)

## Objectif

Atteindre **85% de couverture** de tests unitaires côté **backend** et côté **frontend**, en figeant le comportement des features 01→09.

## État existant

- `back-pvzf-modding.Tests/` : projet de tests backend déjà présent (commits `test(back/tutorial)`).
- `.coverage/`, `coverage-summary.ps1`, `test.cmd` : outillage de couverture déjà en place.
- Front : specs existantes (`meta.service.spec.ts`, etc.) → infra de test Angular en place.

## Dépendances

- **Amont** : features stabilisées + check i18n (les textes ne bougeront plus).
- **Aval** : sert de filet avant E2E (12) et charge (13).

## Étapes principales

### Backend (.NET)
1. Mesurer la couverture actuelle (`coverage-summary.ps1` / `test.cmd`) et lister les zones < 85%.
2. Prioriser : services applicatifs (forum, tuto, notifications, messagerie, modération, upload/Sharp), autorisation (`Roles.CanActOn`), `FileUploadService` (cas magic-number), résolution i18n.
3. Le refacto (repositories par agrégat) rend les services **mockables** → tests sans `DbContext` réel.
4. Couvrir les chemins d'erreur (`ProblemDetails`), pas seulement le happy path.

### Frontend (Angular)
1. Mesurer la couverture (Karma/Jest selon config) et cibler les manques.
2. Tester services (`notification`, `messaging`, `meta`, upload), guards (rôles), pipes, et logique de composants.
3. Mocker HTTP et SignalR.

## Fichiers impactés

- `back-pvzf-modding.Tests/` (nouveaux tests)
- `front/src/**/*.spec.ts`
- Config de couverture / seuils CI (`devops-pvzf-modding`)

## Points d'attention

- **85% comme plancher de qualité, pas comme objectif vide** : couvrir la logique métier et les cas limites, pas gonfler avec des getters triviaux.
- **Seuil bloquant en CI** : faire échouer le build sous 85% (back ET front).
- **Déterminisme** : pas de tests flaky (temps, ordre, état partagé).
- **SignalR/temps réel** : abstraire derrière une interface pour tester sans hub réel.

## Critères d'acceptation

- Couverture ≥ 85% backend et ≥ 85% frontend, vérifiée en CI.
- Le seuil est appliqué et bloque la CI en dessous.
- Les chemins d'erreur des features 01→09 sont couverts.
