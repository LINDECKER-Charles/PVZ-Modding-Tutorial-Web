# PP-F2 · Forum — upvote / downvote des commentaires

> Lot FIX-PREPROD · Domaine : Forum · Type : back+front · Priorité : moyenne · Dépend de : — · Recoupe : [26 Refonte détail question](./26-refonte-detail-question.md)

## Objectif

Permettre d'**upvoter / downvoter un commentaire** d'une question, avec un score agrégé et l'état du vote de l'utilisateur courant.

## État existant (à réutiliser)

- L'entité `Reaction` (`Domain/Entities/Forum/Reaction.cs`) **supporte déjà `CommentId`** (réaction sur commentaire).
- `ReactionType` (`ForumEnums.cs`) = `ThumbsUp, Heart, Tada, Rocket, Eyes, Bug` → **pas de downvote**.
- `ReactionController` expose `POST /api/reactions` (`Toggle`) + `ReactionService`.

## Décision de conception

**Réutiliser le système de réactions** plutôt que créer une entité parallèle :
- Ajouter `ThumbsDown` à `ReactionType`.
- Traiter `ThumbsUp`/`ThumbsDown` comme **mutuellement exclusifs** sur un commentaire (poser l'un retire l'autre ; re-cliquer retire le vote).
- **Score** d'un commentaire = `#ThumbsUp − #ThumbsDown` ; exposer aussi `myVote ∈ {up, down, none}`.

> Alternative écartée (sauf besoin de séparer votes et réactions « emoji ») : entité dédiée `CommentVote`. Plus lourde, redondante avec `Reaction.CommentId`.

## Étapes d'implémentation

### Back
1. `ForumEnums.cs` : ajouter `ThumbsDown` à `ReactionType` (+ migration EF si l'enum est stocké en int : aucune migration de schéma nécessaire, juste une nouvelle valeur ; documenter le mapping).
2. `ReactionService` : logique up/down mutuellement exclusive pour les réactions de type vote sur commentaire (toggle + bascule).
3. DTO de commentaire (liste des commentaires d'un topic) : ajouter `score` (int) et `myVote` (`up|down|none`). Calcul agrégé en requête (pas de N+1).
4. Endpoint : réutiliser `POST /api/reactions` avec `{ commentId, type: ThumbsUp|ThumbsDown }` ; sécurité (auth requise) + `RateLimit`.

### Front
1. `components/forum/topic-detail/comment-thread/` : ajouter les contrôles up/down (SVG `currentColor`, **pas d'émoji**), affichage du score, état actif selon `myVote`.
2. Toggle/bascule optimiste avec rollback en cas d'échec ; feedback inline + toaster.
3. Non connecté → invite à se connecter (pas d'action silencieuse).

## Points d'attention

- **Sécurité** : un utilisateur ne vote qu'une fois (up XOR down) par commentaire ; appliqué côté serveur.
- **Performance** : agréger les scores et `myVote` en une projection lors du chargement des commentaires.
- **a11y** : boutons avec `aria-pressed`, libellés i18n (« Voter pour / contre »).
- Vérifier l'unicité `(UserId, CommentId, type-vote)` côté contrainte/logique.

## Critères d'acceptation

- Un utilisateur connecté peut up/down-voter un commentaire ; le vote est exclusif et annulable.
- Le score et `myVote` sont corrects après rechargement.
- Non connecté : invitation claire à se connecter, aucune action silencieuse.
- Aucun émoji ; contrôles accessibles au clavier.
