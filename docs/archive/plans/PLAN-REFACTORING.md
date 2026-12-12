# Plan de refactoring — PVZ Modding Tutorial Web

Audit du 8 juin 2026. Backend .NET 10 (architecture en couches API/Domain/Infrastructure) + frontend Angular (standalone components, signals). Couverture : duplication/DRY, SOLID/architecture, scalabilité/perf, sécurité/robustesse.

Chaque constat est appuyé sur du code réel (fichier:ligne). Les corrections sont regroupées en **quick wins** (gain immédiat, faible risque) et **chantiers** (refactos structurantes). La priorisation finale est en fin de document.

---

## 1. Backend — Duplication / DRY

### 1.1 Extraction du `userId` dupliquée dans chaque controller
Chaque controller réimplémente sa propre méthode pour lire l'identifiant utilisateur depuis les claims, avec des variantes incohérentes :

- `CommentController.cs:65-83` — `GetCurrentUserId()` (jette) **et** `TryGetCurrentUserId()` (nullable).
- `DonationController.cs:167-171` — `GetCurrentUserIdOrNull()`.
- Le même pattern se retrouve dans la plupart des autres controllers (Forum, Users, Admin…).

Trois noms, trois comportements légèrement différents, pour la même logique (`User.FindFirst(ClaimTypes.NameIdentifier)`).

**Correction** : une seule source de vérité, exposée comme méthodes d'extension sur `ClaimsPrincipal` ou via une `ControllerBase` custom :
```csharp
public static class ClaimsPrincipalExtensions
{
    public static int? GetUserIdOrNull(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

    public static int GetUserId(this ClaimsPrincipal user) =>
        user.GetUserIdOrNull() ?? throw new UnauthorizedAccessException();
}
```
Tous les controllers appellent `User.GetUserId()` / `User.GetUserIdOrNull()`. Supprime ~9 copies.

### 1.2 Construction des `CookieOptions` répétée
Dans `AuthController.cs`, les options du cookie d'auth (HttpOnly, Secure, SameSite, Expires) sont reconstruites à l'identique à chaque set/refresh/delete (~6 occurrences). Risque d'incohérence si une option change sans les autres.

**Correction** : une fabrique unique `BuildAuthCookieOptions(TimeSpan lifetime)` (et une pour le delete), réutilisée partout.

### 1.3 Réponses d'erreur non standardisées
Les controllers renvoient des objets anonymes ad hoc : `BadRequest(new { message = ... })`, `StatusCode(500, new { message = ... })`, parfois `ex.Message` directement (`DonationController.cs:51`). Pas de contrat d'erreur commun côté client.

**Correction** : un type `ApiError` unique + un `ExceptionHandlingMiddleware` (ou `IExceptionHandler` .NET 8+) qui transforme les exceptions métier en réponses normalisées (RFC 7807 `ProblemDetails`). Supprime les try/catch répétés dans les controllers.

### 1.4 Magic strings dispersées
Noms de claims, clés de configuration, noms de cookies, rôles sont répétés en littéral. `Roles.cs` centralise déjà les rôles (bon) ; étendre le principe aux noms de cookies/claims via des constantes.

---

## 2. Backend — SOLID / Architecture

### 2.1 Controllers couplés directement à `AppDbContext` (violation DIP + séparation des couches)
`DonationController.cs:19` injecte `AppDbContext` et exécute des requêtes EF **directement dans le controller** (`GetMyDonations` lignes 97-111, `GetSupporterStatus` lignes 150-164). Le controller fait office de couche d'accès aux données — la couche API connaît le schéma EF.

C'est un pattern récurrent (l'audit relève `AppDbContext` injecté dans plusieurs controllers). À l'inverse, `CommentController` délègue proprement à `ICommentService` — c'est le modèle à généraliser.

**Correction** : aucune requête EF dans un controller. Toute lecture/écriture passe par un service applicatif (`IDonationService`, etc.) qui dépend d'une abstraction. Le controller ne fait que : extraire l'acteur, appeler le service, mapper le résultat en réponse HTTP.

### 2.2 Services applicatifs couplés à `AppDbContext` concret (pas de pattern repository généralisé)
La quasi-totalité des services dépendent directement de `AppDbContext`. Un `IUserRepository`/`UserRepository` existe (bon point), mais le pattern n'est pas généralisé. Conséquence : logique d'accès aux données et logique métier mélangées, tests unitaires difficiles (il faut un vrai DbContext en mémoire).

**Correction** : introduire des repositories (ou au minimum une abstraction `IReadDbContext`/`IUnitOfWork`) par agrégat (Forum, Donations, Tutorial). Les services consomment l'abstraction, ce qui permet le mock en test. À faire de façon incrémentale, agrégat par agrégat — ne pas tout réécrire d'un coup.

### 2.3 Logique métier dans les controllers (violation SRP)
Plusieurs controllers contiennent de la logique qui devrait vivre dans un service : calcul de durée supporter (`DonationController.cs:157-159`), cooldowns, détection de langue, validations. Le controller doit rester une couche de transport mince.

### 2.4 Factories statiques avec dépendances passées en paramètre
`UserFactory.CreateNewUserAsync(request, ISlugService, ct)` passe les dépendances en argument. Acceptable, mais attention au TOCTOU sur le slug unique : entre `GenerateUniqueSlugAsync` et `SaveChanges`, un doublon peut s'insérer. Prévoir un index unique en base (s'il n'existe pas) + retry sur `DbUpdateException`.

---

## 3. Backend — Scalabilité / Performance (EF Core)

### 3.1 Endpoints de liste sans pagination
`DonationController.GetMyDonations` (lignes 97-111) renvoie **toutes** les donations d'un utilisateur sans `Skip/Take`. Sur un gros donateur c'est borné, mais le pattern « liste complète » est à proscrire systématiquement. Vérifier de même les listes Forum (topics, comments) et Admin (users, audit logs).

**Correction** : généraliser le `PagedResult<T>` (déjà présent dans `Dtos/PagedResult.cs`) à tous les endpoints de collection, avec un helper d'extension `IQueryable<T>.ToPagedResultAsync(page, size)`.

> Note d'exactitude : contrairement à ce qu'un premier scan suggérait, `GetMyDonations` **utilise déjà** `AsNoTracking()` et projette directement en DTO via `Select` (lignes 98-110) — c'est correct. Le seul manque ici est la pagination.

### 3.2 N+1 et chargement en mémoire dans le Tutorial
L'audit relève un `LessonService` qui charge des commentaires en mémoire avant de filtrer côté LINQ-to-Objects, et des `Include` en cascade. À vérifier et corriger : filtrer côté base (`Where` avant `ToList`), projeter en DTO, et `AsSplitQuery()` quand plusieurs collections sont incluses pour éviter l'explosion cartésienne.

### 3.3 Lectures qui trackent ou sur-incluent
Généraliser `AsNoTracking()` sur **toutes** les lectures (certaines en sont dépourvues), et supprimer les `Include` non utilisés (ex. `RefreshToken` inclus dans des lectures qui ne s'en servent pas). Préférer la projection `Select` vers DTO à l'`Include` complet d'entités.

### 3.4 Indexes
Vérifier la présence d'index sur les colonnes filtrées/triées fréquemment : `Donation.UserId`, `Comment.TopicId`, `RefreshToken` (lookup), `User.Email` (un index unique existe déjà — bon). Ajouter via migration si absents.

---

## 4. Backend — Sécurité / Robustesse

### 4.1 Race condition dans le rate limiter (élevé — anti-bruteforce)
`RateLimiter.cs:14-27` fait un check-then-set non atomique sur `IMemoryCache` :
```csharp
int count = _cache.GetOrCreate(key, ...);   // lecture
if (count >= limit) return false;
_cache.Set(key, count + 1, ...);            // écriture séparée
```
Sous requêtes concurrentes, plusieurs threads lisent le même `count` → la limite est contournable (utile pour du bruteforce login/register).

**Correction** : rendre l'incrément atomique, p. ex. `lock` par clé (`ConcurrentDictionary<string, object>`) ou `Interlocked` sur un compteur stocké. Pour du multi-instance, prévoir un store distribué (Redis).

### 4.2 Secrets en clair sur disque + réutilisés + SMTP non chiffré
`appsettings.json` et `appsettings.Production.json` contiennent en clair : connection string, mot de passe SMTP, clé JWT, clés Stripe.

- **Bon point** : ces fichiers sont **gitignorés** (`back-pvzf-modding/.gitignore:6-8`), donc *a priori* non commités, et un `appsettings.template.json` sert de modèle. La gravité « secret fuité dans le repo » est donc fortement réduite — **à confirmer** avec `git log` qu'aucune version antérieure ne les a commités.
- **Reste problématique** :
  - Le **même mot de passe** (valeur retirée de ce document) est réutilisé pour la base **et** le SMTP, en **dev et prod** (`appsettings.json:10,17` et `appsettings.Production.json:10,17`). À segmenter (un secret par usage/environnement).
  - `EmailSettings.UseSSL = false` en production (`appsettings.Production.json:15`) → identifiants SMTP en clair sur le réseau. Passer à `true` (STARTTLS/TLS).
  - Idéalement, sortir les secrets de prod du fichier vers des **variables d'environnement** / un gestionnaire de secrets, et ne garder que des placeholders.

### 4.3 Validation d'entrée absente sur les DTOs
Les records de requête n'ont aucune DataAnnotation : `LoginRequest(string Email, string Password)`, `RegisterRequest(...)`. La validation est faite manuellement et de façon dispersée dans les controllers (`EmailNormalizer.IsValid` répété).

**Correction** : annoter les DTOs (`[Required]`, `[EmailAddress]`, `[MinLength]`, `[MaxLength]`) pour bénéficier de la validation automatique du model binding, et supprimer les checks manuels redondants.

### 4.4 `QueuedHostedService` sans try/catch (robustesse)
`QueuedHostedService.cs` exécute `await workItem(stoppingToken)` sans capture d'exception. Une seule tâche qui jette **arrête tout le worker** → plus aucun email/log d'audit traité, en silence.

**Correction** : entourer l'exécution de chaque work item d'un try/catch qui log et continue la boucle.

### 4.5 Audit logging « fire-and-forget » sur actions critiques
Les logs d'audit (LOGIN, REGISTER, LOGOUT) sont enfilés sans être attendus ; les métadonnées HTTP (IP, headers) sont lues au moment de l'exécution différée, après possible disparition du contexte. Risque de logs incomplets.

**Correction** : capturer les métadonnées HTTP **au moment de l'enqueue** (snapshot), pas dans le background.

### 4.6 Durcissement HTTP transverse
- CORS : `AllowAnyHeader()/AllowAnyMethod()` + `AllowCredentials()` → restreindre aux headers/méthodes réellement utilisés.
- Headers de sécurité absents : ajouter `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, HSTS, CSP via un middleware.
- Webhook Stripe : limiter la taille du payload lu (`DonationController.cs:63-65` lit le body sans borne) et envisager un rate-limit dédié. **Bon point** : l'idempotence via `ProcessedStripeEvents` + index unique est déjà en place.
- `BackgroundTaskQueue` : `TryDequeue(out var w); return w!;` — le `!` masque un null possible. Gérer explicitement.

---

## 5. Frontend — Duplication / DRY

### 5.1 `AbstractRequestService` sous-exploitée
`abstract-request.service.ts:21-62` n'expose qu'un `request<T>()` générique (méthode + URL + body) et un `requestNoAuth`. **Aucun helper CRUD** : chaque service enfant reconstruit méthode HTTP + URL à la main, répétant le même pattern dans ~13 services (user, admin, forum, tutorial, payment, search, i18n).

**Correction** : enrichir la classe de base avec des helpers typés qui factorisent le verbe et l'assemblage d'URL :
```typescript
protected get<T>(path: string, params?: HttpParams) {
  return this.request<T>('GET', this.url(path, params));
}
protected post<T>(path: string, body?: unknown) {
  return this.request<T>('POST', this.url(path), body);
}
// put, patch, delete…
private url(path: string, params?: HttpParams) {
  const qs = params?.toString();
  return `${this.baseUrl}${path}${qs ? '?' + qs : ''}`;
}
```
Les services enfants se réduisent alors à déclarer leurs endpoints. Construction d'URL aujourd'hui incohérente (concat de strings vs `URLSearchParams`) → unifiée.

### 5.2 Gestion d'erreurs HTTP éparpillée
Seul l'interceptor (`auth-interceptor.ts`) traite le 401 ; le reste de la gestion d'erreur est dupliqué dans chaque composant. Et tous les services ne passent pas par un point commun.

**Correction** : centraliser le mapping erreur HTTP → message utilisateur dans l'interceptor (ou un `ErrorService`), pour que les composants n'aient plus qu'à afficher.

### 5.3 Endpoints en dur, pas de constantes
Les chemins d'API sont des littéraux répétés. Introduire un module de constantes d'endpoints (ou un par domaine) pour éviter les fautes de frappe et faciliter les renommages.

### 5.4 Guards quasi identiques
`auth.guard` et `is-admin.guard` partagent ~70 % de code (récupération user, redirection). Factoriser la logique commune (un guard paramétrable par rôle, ou une fonction utilitaire partagée).

---

## 6. Frontend — SOLID / Architecture composants

### 6.1 Logique de formulaire dupliquée (état error/success/loading)
Les composants `auth/*` (login, register, forgot-password, reset-password) et `user/profil/*` (edit-email, edit-name, edit-password) réimplémentent tous le même triptyque `error / success / isLoading` + le même schéma de `subscribe({ next, error })`, avec des noms incohérents (`error` vs `errorMessage`, `success` vs `successMessage`).

**Correction** : un service réutilisable (signals) qui encapsule l'état de soumission :
```typescript
@Injectable()
export class FormState {
  readonly error = signal<string | null>(null);
  readonly success = signal<string | null>(null);
  readonly loading = signal(false);
  run<T>(obs: Observable<T>, successKey: string, errorKey: string): Observable<T> { … }
}
```
+ un composant wrapper `FormActionComponent` pour le markup commun (voir 7.1).

### 6.2 Orchestration métier dans les composants (violation SRP)
`delete-account.component.ts:44-66` enchaîne `login → deleteUser → logout` en **subscribe imbriqués** directement dans le composant. C'est une séquence métier sensible qui n'a rien à faire dans la couche UI.

**Correction** : déplacer l'orchestration dans un service (`switchMap` au lieu de subscribe imbriqués), le composant ne fait qu'appeler et afficher.

### 6.3 Fuites mémoire — timers et abonnements non nettoyés
- `forgot-password.component.ts` et `confirm-email.component.ts` : `setInterval` de cooldown **sans `ngOnDestroy`/`DestroyRef`** → l'intervalle survit à la destruction du composant. Typage `any` au lieu de `ReturnType<typeof setInterval>`.
- `edit-email.component.ts:73-97` : **subscribe imbriqué** (`patchUserEmail` → `refresh`) sans `takeUntilDestroyed`.

**Correction** : `inject(DestroyRef)` + `takeUntilDestroyed()` pour les flux, `destroyRef.onDestroy(() => clearInterval(...))` pour les timers, ou remplacer les timers par `interval()` RxJS piping `takeUntilDestroyed`.

> Bons exemples déjà en place à généraliser : `markdown-editor` (signals + `OnPush` + `takeUntilDestroyed`), `code-block` (cleanup explicite des timers), `admin-users` (`Subject` + `debounceTime` + `unsubscribe`).

### 6.4 Validation dupliquée (getter + submit)
`register.component.ts` et `edit-password.component.ts` valident le mot de passe deux fois (getter de template + re-check au submit). Préférer un **Validator** Angular réutilisable (`passwordStrengthValidator`) branché sur le `FormControl`.

---

## 7. Frontend — Templates / Clean code

### 7.1 Templates HTML dupliqués à ~90 %
Les écrans `auth/*` et `user/profil/edit-*` partagent la même coquille : `action-shell` → lien retour → `action-hero` (eyebrow/title/lead) → `action-card` avec blocs d'alerte error/success → formulaire. Seules changent les clés i18n. Toute correction CSS/structure doit aujourd'hui être répétée ~7 fois.

**Correction** : un composant `FormActionComponent` (inputs : `backLink`, clés i18n, signals `error`/`success`) avec `<ng-content>` pour le corps du formulaire.

### 7.2 Valeurs en dur
Montants de dons en dur et dupliqués (`donation.component.ts`, presets oneshot/monthly/yearly). Externaliser dans un `donation.config.ts`.

---

## 8. Migration vers le zoneless (cible perf de fin de chantier frontend)

**Objectif** : retirer `zone.js` et activer `provideZonelessChangeDetection()`. Le bénéfice n'est pas l'hydratation (qui reste automatique) mais le **déclencheur de la détection de changement** : la CD n'est plus relancée globalement à chaque tick async patché par Zone.js, mais uniquement par des sources explicites — `signal()` qui change, `async` pipe, events de template, `markForCheck()`. Résultat : moins de cycles de CD parasites, bundle allégé, et alignement avec la direction d'Angular.

### Pourquoi c'est une cible, pas un quick win
Le zoneless ne **cause** pas les lenteurs : il les **révèle**. Aujourd'hui, des composants (`login`, `register`, `edit-email`, `forgot-password`…) stockent leur état dans des champs plats (`this.error`, `this.success`, `this.isLoading`) mis à jour dans des `subscribe` imbriqués ou des `setInterval`. En mode Zone.js, la CD est relancée après chaque callback async, donc l'UI se rafraîchit. **En zoneless, ce code cesserait de rafraîchir l'UI** : une mutation de champ non-signal dans un `subscribe` ne déclenche plus aucune CD. Activer le flag avant d'avoir rendu l'app *signal-first* casserait l'affichage partout où il y a de l'async hors signal.

### Séquencement obligatoire
1. **Rendre l'état réactif (signals)** : convertir l'état des composants (error/success/loading et données) en `signal`/`computed`. S'appuie directement sur le service `FormState` (§6.1) et sur la suppression des `subscribe` imbriqués / `setInterval` non nettoyés (§6.3). C'est le gros du travail.
2. **`OnPush` partout** : généraliser `ChangeDetectionStrategy.OnPush` (déjà en place sur `markdown-editor`, `code-block` — à répliquer). À ce stade, l'app est déjà très proche du comportement zoneless et la majeure partie du gain perf est acquise.
3. **Activer le zoneless** : remplacer `provideZoneChangeDetection()` par `provideZonelessChangeDetection()`, retirer `zone.js` des `polyfills` (`angular.json` + `main.ts`). À ce point, c'est quasi un non-événement.

### Checklist de prérequis avant d'activer le flag
- [ ] Tout l'état d'affichage passe par des signals (ou `async` pipe), plus de mutation de champs plats dans des callbacks async.
- [ ] Plus aucun `subscribe` imbriqué qui met à jour l'UI ; flux composés via `switchMap`/`tap` + `takeUntilDestroyed`.
- [ ] Tous les `setInterval`/`setTimeout` qui affectent l'UI sont remplacés par `interval()`/`timer()` RxJS ou suivis d'un `markForCheck()`/signal.
- [ ] `OnPush` sur l'ensemble des composants.
- [ ] Audit des libs tierces : vérifier que les dépendances (ex. SignalR, éditeur markdown) ne reposent pas sur Zone.js pour propager leurs mises à jour ; sinon, encapsuler leurs callbacks dans une mise à jour de signal.
- [ ] Vérifier le rendu SSR + hydratation sur les pages clés après bascule.

### Mesure
Avant/après : profiler le nombre de cycles de CD (Angular DevTools) sur les écrans lourds (forum, tutorial, admin) pour quantifier le gain réel.

> **Ordre global du chantier** : cette migration (et l'ensemble du chantier de refacto front + back ci-dessus) précède l'ajout de la couche de tests. On stabilise d'abord l'architecture et le modèle de réactivité, **puis** on écrit les tests sur une base saine.

---

## 9. Priorisation

### Quick wins (faible risque, fort ratio gain/effort)
1. **Sécurité** : `UseSSL=true` SMTP en prod ; restreindre CORS headers/méthodes ; borne de taille sur le payload webhook ; try/catch dans `QueuedHostedService`. *(4.2, 4.4, 4.6)*
2. **Rate limiter atomique** — corrige une vraie faille anti-bruteforce. *(4.1)*
3. **Extension `ClaimsPrincipal.GetUserId()`** — supprime ~9 duplications, sans risque. *(1.1)*
4. **Helpers CRUD dans `AbstractRequestService`** — allège les 13 services frontend. *(5.1)*
5. **DataAnnotations sur les DTOs** — validation gratuite, retire du code manuel. *(4.3)*
6. **Fuites mémoire timers/subscribe** (`forgot-password`, `confirm-email`, `edit-email`) — bugs réels. *(6.3)*
7. **Pagination systématique** via `PagedResult` sur les endpoints de liste. *(3.1)*

### Chantiers structurants (à planifier, incrémental)
1. **Middleware d'erreurs + contrat `ApiError`/ProblemDetails** ; retrait des try/catch des controllers. *(1.3)*
2. **Sortir l'accès EF des controllers** → tout passe par des services. *(2.1, 2.3)*
3. **Généraliser le pattern repository / abstraction de données**, agrégat par agrégat, pour la testabilité. *(2.2)*
4. **`FormState` service + `FormActionComponent`** côté Angular → factorise auth + profil (logique ET template). *(6.1, 7.1)*
5. **Migration zoneless** — aboutissement du chantier front : app signal-first → `OnPush` partout → activation du flag zoneless. À faire **après** le 4. *(8)*
6. **Audit perf EF** (N+1 Tutorial, `AsNoTracking` partout, `Include`→`Select`, `AsSplitQuery`, indexes). *(3.2, 3.3, 3.4)*
7. **Centraliser endpoints + gestion d'erreur frontend** ; factoriser les guards. *(5.2, 5.3, 5.4)*
8. **Gestion des secrets** (variables d'env / vault) + segmentation des mots de passe. *(4.2)*

> La couche de tests (unitaires/intégration) vient **après** ces chantiers, une fois l'architecture et le modèle de réactivité stabilisés.

### À vérifier avant d'agir
- `git log` sur `appsettings*.json` pour confirmer qu'aucun secret n'a jamais été commité (sinon : rotation des clés Stripe/JWT/DB/SMTP).
- Présence effective des index EF cités en 3.4.
- Étendue réelle du N+1 Tutorial (3.2) sur le code à jour.

---

## Points positifs (à préserver / généraliser)
- Architecture en couches déjà posée (API/Domain/Infrastructure) et `CommentController` qui délègue proprement à son service.
- `Roles.cs` centralise les rôles ; `PagedResult` et `IUserRepository` existent déjà — il s'agit de **généraliser** ces bons patterns, pas de tout réinventer.
- Idempotence Stripe via `ProcessedStripeEvents` + index unique.
- Frontend : usage moderne et correct des signals/`OnPush`/`takeUntilDestroyed` dans `markdown-editor`, `code-block`, `admin-users` — modèles à répliquer.
- JWT access token à courte durée (5 min) avec refresh token séparé.
