# 34 · Système de signalement (reporting) + page de modération dédiée

> Phase 1 — Feature · Dépend de : [33 Modération + rôles](./33-systeme-moderation-roles.md) · Lié à : [05](./05-role-moderateur.md), [26 Détail Question](./26-refonte-detail-question.md), [30 Messagerie](./30-refonte-messagerie.md)

## Objectif

Permettre de **signaler** un **sujet (poste)**, un **commentaire** et un **message privé**, et regrouper les signalements dans une **page dédiée** aux **modérateurs et admins** pour analyse et traitement.

## État existant (audit)

Reporting **partiel, sujets seulement** :
- Entité `TopicReport` (Reporter, Topic, Reason, `ReportStatus`, résolution) + index unique anti-doublon.
- Création : `POST /api/topics/{id}/report` (auth, RateLimit 5/min, motif 5–1000 car., idempotent).
- Lecture : `GET /api/admin/reports` (paginé, lecture seule, **`ModderPolicy`**).
- Front : bouton signaler dans `topic-detail` (modale).

**Manques** : pas de report **commentaire** ni **message privé** ; **aucune page front** ne consomme `/admin/reports` (endpoint déclaré, jamais appelé) ; **aucun traitement** (résoudre/rejeter — champs `ResolvedAt`/`ResolvedByUserId` jamais écrits).

## Étapes principales

### Backend
1. **Généraliser l'entité** : `Report` polymorphe avec discriminateur `TargetType` (`Topic` | `Comment` | `Message`) + `TargetId`, plus `Reporter`, `Reason`, `Status`, résolution. (Alternative : 3 entités séparées — le polymorphe simplifie la file unifiée ; recommandé.) Migration EF (en conservant/migrant `TopicReport`).
2. **Endpoints de création** : `POST /api/comments/{id}/report` et `POST /api/messages/{id}/report`, mêmes garde-fous que `ReportTopic` (motif, anti-doublon, RateLimit). Étendre `IReportService`/`ReportService`.
3. **Lister / traiter** : `GET /api/admin/reports` agrège les 3 types (filtre par type/statut) ; `POST /api/admin/reports/{id}/resolve` et `/reject` (écrivent la résolution + **audit**). Passer le contrôleur sous **`ModerationPolicy`** ([33](./33-systeme-moderation-roles.md)).
4. Chaque item de la file expose un **lien navigable vers la cible** (slug du sujet déjà présent ; prévoir l'équivalent pour commentaire/MP) et le contexte (auteur, extrait, date, motif, nb de signalements).

### Frontend
1. **Page dédiée** `admin/reports` (ou onglet dans `admin/moderation`) : liste paginée des signalements, filtres (type/statut), aperçu de la cible, actions **résoudre/rejeter**, lien vers la cible. Accessible **MODÉRATEUR+**.
2. **Boutons « signaler »** : sur **commentaire** (`comment-thread`) et **message privé** (`messaging`), sur le modèle de la modale existante de `topic-detail` (motif obligatoire). Réutiliser les composants partagés ([24](./24-design-system-composants-partages.md)) — pas d'émoji (icône « flag » SVG).
3. Émettre une **notification** au modérateur (optionnel) ou simple compteur de file.

## Fichiers impactés

- `back/Domain/Entities/.../Report.cs` (+ migration), `ReportService`/`IReportService`, `AdminReportsController`, `TopicController`/`CommentController`/`MessagingController` (endpoints report), `ReportRecords` (DTO), `AppDbContext`
- `front/.../components/admin/reports/` (nouveau), `comment-thread`, `messaging`, `services/request` (endpoints), i18n

## Points d'attention

- **Confidentialité MP** : signaler/consulter un message privé = donnée sensible → strictement MODÉRATEUR+, **tracé dans l'audit**, cohérent avec la politique de confidentialité ([07](./07-preprod-mentions-legales.md)) et la feature [20](./20-moderation-messages-images-utilisateur.md).
- **Anti-abus** : RateLimit + anti-doublon (un utilisateur ne signale qu'une fois la même cible).
- **Cohérence rôles** : la file passe en `ModerationPolicy` (aujourd'hui `ModderPolicy`) — dépend de [33](./33-systeme-moderation-roles.md).
- **Traitement complet** : résoudre/rejeter doit écrire la résolution et apparaître dans l'audit.

## Critères d'acceptation

- Un utilisateur peut signaler un sujet, un commentaire et un message privé (motif obligatoire, anti-doublon).
- Les signalements apparaissent dans une page dédiée MODÉRATEUR+ avec filtres, aperçu et lien vers la cible.
- Un modérateur peut résoudre/rejeter ; l'action est journalisée.
- Aucun émoji ; UI cohérente avec la charte ; MP traités avec confidentialité + audit.
