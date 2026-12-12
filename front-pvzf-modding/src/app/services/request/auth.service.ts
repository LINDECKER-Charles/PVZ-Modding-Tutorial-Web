import { Injectable, Injector, PLATFORM_ID, computed, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { isPlatformBrowser } from '@angular/common';
import { Router } from '@angular/router';
import { toObservable } from '@angular/core/rxjs-interop';
import { firstValueFrom, Observable, of } from 'rxjs';
import { catchError, finalize, map, shareReplay, switchMap, tap } from 'rxjs/operators';

import { environment } from '../../../environments/environment';
import type { NotificationSignalRService } from '../user/notification-signalr.service';
import { isAdminRole, isModdeurRole, isModeratorRole, isSuperAdmin, Roles } from '../../models/user/roles';
import { LanguageService } from '../core/language';
import { API } from './api-endpoints';

export interface AuthUser {
  email: string;
  role: string;
  /** Motif de gel, renvoyé par l'endpoint `/auth` quand le compte est gelé (rôle BANNED). */
  frozenReason?: string | null;
}

type AuthStatus = 'unknown' | 'loading' | 'authenticated' | 'anonymous';

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private static readonly GUEST_ONLY_ROUTES = [
    '/login',
    '/register',
    '/send-reset-password'
  ];

  /**
   * Témoin de session côté front. Les cookies d'auth étant HttpOnly, le front ne
   * peut pas savoir si une session existe sans interroger l'API ; ce marqueur
   * `localStorage` est posé à chaque entrée de session réussie et purgé à chaque
   * sortie (logout, rejet 401/403 du probe ou du refresh). Sans témoin, le probe
   * initial bascule en anonyme sans appel réseau : un visiteur anonyme ne génère
   * plus de 401 console au bootstrap.
   *
   * Limite multi-onglets (sémantique localStorage simple, assumée) : un onglet qui
   * logout ne notifie pas les autres ; ils restent « authentifiés » côté front
   * jusqu'à leur prochain probe/requête (qui échouera en 401 et purgera le témoin).
   */
  private static readonly SESSION_WITNESS_KEY = 'pvzf.session';

  /** Racine API (équivalent de `AbstractRequestService.baseUrl`) ; chemins via `API.auth.*`. */
  private readonly apiRoot = `${environment.apiUrl}/api`;
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private readonly injector = inject(Injector);
  private signalRRef: NotificationSignalRService | null = null;
  private refreshInFlight: Observable<boolean> | null = null;

  /**
   * Résolution paresseuse du service SignalR via l'injecteur. Évite l'import
   * statique de la stack SignalR au chargement d'AuthService (poids du bundle
   * initial) et toute réintroduction d'un cycle de modules via NotificationService
   * -> AbstractRequestService ("Class extends value undefined" à l'extraction SSR).
   */
  private async signalR(): Promise<NotificationSignalRService> {
    if (!this.signalRRef) {
      const { NotificationSignalRService } = await import('../user/notification-signalr.service');
      this.signalRRef = this.injector.get(NotificationSignalRService);
      this.signalRRef.useSessionRefresher(() => firstValueFrom(this.refresh()));
    }
    return this.signalRRef;
  }

  private readonly userState = signal<AuthUser | null>(null);
  private readonly statusState = signal<AuthStatus>('unknown');

  public readonly userSignal = computed(() => this.userState());
  public readonly statusSignal = computed(() => this.statusState());
  public readonly isLoggedSignal = computed(() => this.statusState() === 'authenticated');
  public readonly isAdminSignal = computed(() => isAdminRole(this.userState()?.role));
  public readonly isModdeurSignal = computed(() => isModdeurRole(this.userState()?.role));
  /** Modération (masquage, gel, signalements) : rang ≥ MODERATEUR. */
  public readonly isModeratorSignal = computed(() => isModeratorRole(this.userState()?.role));
  public readonly isSuperAdminSignal = computed(() => isSuperAdmin(this.userState()?.role));
  /** Compte gelé : rôle BANNED. Désactive les actions d'écriture côté front. */
  public readonly isFrozenSignal = computed(() => this.userState()?.role === Roles.Banned);
  /** Motif de gel (null si non gelé ou non renvoyé par le back). */
  public readonly frozenReasonSignal = computed(() => this.userState()?.frozenReason ?? null);
  public readonly isReadySignal = computed(() => {
    const status = this.statusState();
    return status === 'authenticated' || status === 'anonymous';
  });

  public readonly user$ = toObservable(this.userSignal, { injector: this.injector });
  public readonly isLogged$ = toObservable(this.isLoggedSignal, { injector: this.injector });
  public readonly isAdmin$ = toObservable(this.isAdminSignal, { injector: this.injector });
  public readonly isModdeur$ = toObservable(this.isModdeurSignal, { injector: this.injector });
  public readonly isModerator$ = toObservable(this.isModeratorSignal, { injector: this.injector });
  public readonly isSuperAdmin$ = toObservable(this.isSuperAdminSignal, { injector: this.injector });

  public init(force = false): Observable<AuthUser | false> {
    if (!this.isBrowser) {
      this.applyAnonymousState(false);
      return of(false);
    }

    if (!force && this.isReadySignal()) {
      return of(this.userState() ?? false);
    }

    // Probe initial (non forcé) sans témoin de session : visiteur anonyme,
    // aucun appel réseau (zéro 401 console). Les appels forcés (post-login,
    // post-refresh) probent toujours : la session vient d'être (r)ouverte.
    if (!force && !this.hasSessionWitness()) {
      this.applyAnonymousState(false);
      return of(false);
    }

    this.statusState.set('loading');

    return this.http.get<AuthUser>(`${this.apiRoot}${API.auth.base}`, {
      withCredentials: true
    }).pipe(
      tap((user) => this.applyAuthenticatedState(user)),
      map((user) => user),
      catchError((error: unknown) => {
        this.clearWitnessOnAuthRejection(error);
        this.applyAnonymousState();
        return of(false as const);
      })
    );
  }

  public ensureSession(force = false): Observable<AuthUser | false> {
    return this.init(force);
  }

  public login(email: string, password: string): Observable<AuthUser | false> {
    this.statusState.set('loading');

    return this.http.post<void>(`${this.apiRoot}${API.auth.login}`, { email, password }, {
      withCredentials: true
    }).pipe(
      switchMap(() => this.init(true))
    );
  }

  public register(email: string, password: string, username: string): Observable<AuthUser | false> {
    this.statusState.set('loading');

    return this.http.post<void>(`${this.apiRoot}${API.auth.register}`, { email, password, username }, {
      withCredentials: true
    }).pipe(
      switchMap(() => this.init(true))
    );
  }

  public refresh(): Observable<boolean> {
    if (!this.isBrowser) {
      this.applyAnonymousState(false);
      return of(false);
    }

    // Une seule rotation à la fois (intercepteur HTTP et hub SignalR peuvent la demander
    // ensemble) : le refresh token est à usage unique, un second appel concurrent présenterait
    // un jeton déjà consommé et fermerait la session.
    if (!this.refreshInFlight) {
      this.statusState.set('loading');
      this.refreshInFlight = this.http.post<void>(`${this.apiRoot}${API.auth.refresh}`, {}, {
        withCredentials: true
      }).pipe(
        switchMap(() => this.init(true)),
        map((user) => !!user),
        catchError((error: unknown) => {
          this.clearWitnessOnAuthRejection(error);
          this.applyAnonymousState();
          return of(false);
        }),
        finalize(() => {
          this.refreshInFlight = null;
        }),
        shareReplay({ bufferSize: 1, refCount: false }),
      );
    }
    return this.refreshInFlight;
  }

  public logout(): void {
    this.http.post<void>(`${this.apiRoot}${API.auth.logout}`, {}, {
      withCredentials: true
    }).subscribe({
      next: () => {
        void this.completeLogout();
      },
      error: () => {
        void this.completeLogout();
      }
    });
  }

  public getUser(): AuthUser | null {
    return this.userState();
  }

  public isLogged(): boolean {
    return this.isLoggedSignal();
  }

  public isAdmin(): boolean {
    return this.isAdminSignal();
  }

  public isModdeur(): boolean {
    return this.isModdeurSignal();
  }

  public isModerator(): boolean {
    return this.isModeratorSignal();
  }

  public isSuperAdmin(): boolean {
    return this.isSuperAdminSignal();
  }

  private applyAuthenticatedState(user: AuthUser): void {
    this.setSessionWitness();
    this.userState.set(user);
    this.statusState.set('authenticated');
    void this.signalR().then((s) => s.startConnection());
    this.redirectAuthenticatedUserFromGuestOnlyRoutes();
  }

  private applyAnonymousState(stopRealtime = true): void {
    this.userState.set(null);
    this.statusState.set('anonymous');

    if (stopRealtime) {
      void this.signalR().then((s) => s.stopConnection());
    }
  }

  private async completeLogout(): Promise<void> {
    this.clearSessionWitness();
    this.applyAnonymousState(false);
    await (await this.signalR()).stopConnection();
    await this.router.navigate(['/', this.currentLang(), 'login']);
  }

  /**
   * Témoin présent ? En cas de stockage indisponible (mode privé restrictif,
   * storage désactivé), on retombe sur le comportement historique (probe réseau) :
   * fail-open, jamais de session perdue à cause du stockage.
   */
  private hasSessionWitness(): boolean {
    if (!this.isBrowser) {
      return false;
    }
    try {
      return localStorage.getItem(AuthService.SESSION_WITNESS_KEY) === '1';
    } catch {
      return true;
    }
  }

  private setSessionWitness(): void {
    if (!this.isBrowser) {
      return;
    }
    try {
      localStorage.setItem(AuthService.SESSION_WITNESS_KEY, '1');
    } catch {
      // Stockage indisponible : on retombe sur le probe réseau systématique.
    }
  }

  private clearSessionWitness(): void {
    if (!this.isBrowser) {
      return;
    }
    try {
      localStorage.removeItem(AuthService.SESSION_WITNESS_KEY);
    } catch {
      // Stockage indisponible : rien à purger.
    }
  }

  /**
   * Purge le témoin uniquement sur rejet d'authentification explicite (401/403) :
   * une erreur réseau transitoire (status 0, 5xx) ne doit pas faire perdre la
   * session côté front — le prochain probe retentera.
   */
  private clearWitnessOnAuthRejection(error: unknown): void {
    const status = error instanceof HttpErrorResponse ? error.status : 0;
    if (status === 401 || status === 403) {
      this.clearSessionWitness();
    }
  }

  private redirectAuthenticatedUserFromGuestOnlyRoutes(): void {
    if (!this.isBrowser) {
      return;
    }

    // URL préfixée par la langue (`/<lang>/login`...) : on compare le chemin sans le préfixe.
    const path = this.stripLangPrefix(this.router.url);
    const isGuestOnlyRoute = AuthService.GUEST_ONLY_ROUTES.some((route) =>
      path === route || path.startsWith(`${route}?`) || path.startsWith(`${route}#`)
    );

    if (isGuestOnlyRoute) {
      void this.router.navigate(['/', this.currentLang(), 'profil']);
    }
  }

  /**
   * Langue active, résolue paresseusement via l'injecteur pour éviter la dépendance
   * circulaire LanguageService -> AuthService.
   */
  private currentLang(): string {
    return this.injector.get(LanguageService).current();
  }

  /** Retire le segment `/:lang` initial de l'URL pour comparer aux chemins applicatifs. */
  private stripLangPrefix(url: string): string {
    const match = /^\/[^/?#]+(\/[^?#]*|)([?#].*)?$/.exec(url);
    if (!match) {
      return url;
    }
    return `${match[1] || '/'}${match[2] ?? ''}`;
  }
}
