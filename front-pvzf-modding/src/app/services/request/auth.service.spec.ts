import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { PLATFORM_ID } from '@angular/core';
import { Router } from '@angular/router';

import { AuthService, AuthUser } from './auth.service';
import { NotificationSignalRService } from '../user/notification-signalr.service';
import { LanguageService } from '../core/language';

/** Attend qu'une condition devienne vraie (poll par macrotâches), avec garde-fou. */
async function waitFor(predicate: () => boolean, timeoutMs = 2000): Promise<void> {
  const start = Date.now();
  while (!predicate()) {
    if (Date.now() - start > timeoutMs) {
      throw new Error('waitFor: condition non satisfaite avant le délai imparti');
    }
    await new Promise<void>((resolve) => setTimeout(resolve));
  }
}

const SESSION_WITNESS_KEY = 'pvzf.session';

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  let router: { url: string; navigate: jasmine.Spy };
  let signalR: jasmine.SpyObj<Pick<NotificationSignalRService, 'startConnection' | 'stopConnection' | 'useSessionRefresher'>>;
  /** Backing store des spies localStorage : isole les specs du vrai stockage navigateur. */
  let store: Record<string, string>;

  /** Pose le témoin de session : pré-condition des specs qui attendent un probe réseau. */
  const seedWitness = (): void => {
    store[SESSION_WITNESS_KEY] = '1';
  };

  beforeEach(() => {
    store = {};
    spyOn(localStorage, 'getItem').and.callFake((k) => store[k] ?? null);
    spyOn(localStorage, 'setItem').and.callFake((k, v) => (store[k] = v));
    spyOn(localStorage, 'removeItem').and.callFake((k) => {
      delete store[k];
    });

    router = {
      url: '/en/login',
      navigate: jasmine.createSpy('navigate').and.resolveTo(true)
    };
    signalR = jasmine.createSpyObj<Pick<NotificationSignalRService, 'startConnection' | 'stopConnection' | 'useSessionRefresher'>>(
      'NotificationSignalRService',
      ['startConnection', 'stopConnection', 'useSessionRefresher']
    );
    signalR.startConnection.and.resolveTo();
    signalR.stopConnection.and.resolveTo();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withXhr()),
        provideHttpClientTesting(),
        { provide: Router, useValue: router },
        { provide: PLATFORM_ID, useValue: 'browser' },
        { provide: NotificationSignalRService, useValue: signalR },
        // AuthService résout LanguageService paresseusement via l'injecteur (currentLang()
        // pour la redirection). Stub minimal pour éviter d'instancier le vrai service
        // (qui injecte TranslateService et créerait un cycle Language -> Auth).
        { provide: LanguageService, useValue: { current: () => 'en' } }
      ]
    });

    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('restores the user during refresh and leaves guest-only routes', async () => {
    // Préchauffe le cache du module SignalR : `AuthService` le charge par import()
    // dynamique au moment de l'authentification ; sans warm-up le module se résout
    // après la fin du test (injecteur détruit -> NG0205).
    await import('../user/notification-signalr.service');

    let result: boolean | undefined;

    service.refresh().subscribe((value) => {
      result = value;
    });

    httpMock.expectOne((req) => req.method === 'POST' && req.url.endsWith('/api/auth/refresh')).flush({});
    httpMock.expectOne((req) => req.method === 'GET' && req.url.endsWith('/api/auth')).flush({
      email: 'test@example.com',
      role: 'USER'
    });

    // L'état authentifié et la redirection hors route invité sont synchrones.
    expect(result).toBeTrue();
    expect(service.isLogged()).toBeTrue();
    expect(service.isAdmin()).toBeFalse();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'profil']);

    // Le démarrage SignalR enchaîne un import() dynamique puis startConnection().
    // L'import se résout de façon asynchrone (macrotâche selon le bundler de test) :
    // on attend que le spy soit appelé plutôt que de deviner un nombre de ticks.
    await waitFor(() => signalR.startConnection.calls.any());
    expect(signalR.startConnection).toHaveBeenCalled();
  });

  describe('login', () => {
    it('POST login puis init(true) restaure l utilisateur', async () => {
      await import('../user/notification-signalr.service');
      let result: AuthUser | false | undefined;
      service.login('a@b.com', 'pw').subscribe((v) => (result = v));

      const post = httpMock.expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/login'));
      expect(post.request.body).toEqual({ email: 'a@b.com', password: 'pw' });
      post.flush({});
      httpMock.expectOne((r) => r.method === 'GET' && r.url.endsWith('/api/auth')).flush({
        email: 'a@b.com',
        role: 'ADMIN',
      });

      expect(service.isLogged()).toBeTrue();
      expect(service.isAdmin()).toBeTrue();
      expect((result as AuthUser).email).toBe('a@b.com');
    });
  });

  describe('register', () => {
    it('POST register avec username puis init', async () => {
      await import('../user/notification-signalr.service');
      service.register('a@b.com', 'pw', 'nick').subscribe();
      const post = httpMock.expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/register'));
      expect(post.request.body).toEqual({ email: 'a@b.com', password: 'pw', username: 'nick' });
      post.flush({});
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush({ email: 'a@b.com', role: 'USER' });
      expect(service.isLogged()).toBeTrue();
    });
  });

  describe('init', () => {
    it('met en anonyme et stoppe le temps réel sur 401', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      let result: AuthUser | false | undefined;
      service.init().subscribe((v) => (result = v));
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush(null, { status: 401, statusText: 'Unauthorized' });
      expect(result).toBeFalse();
      expect(service.isLogged()).toBeFalse();
      expect(service.getUser()).toBeNull();
      await waitFor(() => signalR.stopConnection.calls.any());
    });

    it('retourne l état en cache sans requête si déjà prêt et non forcé', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      service.init().subscribe();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush({ email: 'x@y.com', role: 'USER' });
      expect(service.isLogged()).toBeTrue();

      // 2e appel non forcé : isReadySignal vrai => of(user), aucune requête.
      let cached: AuthUser | false | undefined;
      service.init().subscribe((v) => (cached = v));
      httpMock.expectNone((r) => r.url.endsWith('/api/auth'));
      expect((cached as AuthUser).email).toBe('x@y.com');
    });
  });

  describe('témoin de session (pvzf.session)', () => {
    it('pas de témoin : init() bascule en anonyme sans aucune requête HTTP', () => {
      let result: AuthUser | false | undefined;
      service.init().subscribe((v) => (result = v));

      httpMock.expectNone((r) => r.url.endsWith('/api/auth'));
      expect(result).toBeFalse();
      expect(service.statusSignal()).toBe('anonymous');
      expect(service.isReadySignal()).toBeTrue();
      expect(service.getUser()).toBeNull();
    });

    it('témoin présent : init() probe GET /api/auth et pose l état authentifié', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      service.init().subscribe();

      httpMock.expectOne((r) => r.method === 'GET' && r.url.endsWith('/api/auth')).flush({
        email: 'x@y.com',
        role: 'USER',
      });
      expect(service.isLogged()).toBeTrue();
      expect(store[SESSION_WITNESS_KEY]).toBe('1');
    });

    it('probe 401 (témoin périmé) : purge le témoin et passe en anonyme', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      service.init().subscribe();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush(null, { status: 401, statusText: 'Unauthorized' });

      // Témoin purgé : le prochain bootstrap (cf. premier cas) basculera en anonyme
      // sans requête — une seule salve d'erreurs console par session expirée.
      expect(store[SESSION_WITNESS_KEY]).toBeUndefined();
      expect(service.statusSignal()).toBe('anonymous');
      // Laisse se résoudre l'arrêt temps réel (import dynamique) avant le teardown.
      await waitFor(() => signalR.stopConnection.calls.any());
    });

    it('refresh 401 : purge le témoin', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      service.refresh().subscribe();
      httpMock
        .expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/refresh'))
        .flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(store[SESSION_WITNESS_KEY]).toBeUndefined();
      await waitFor(() => signalR.stopConnection.calls.any());
    });

    it('erreur réseau du probe (status 0) : conserve le témoin pour retenter plus tard', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      service.init().subscribe();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).error(new ProgressEvent('error'));

      expect(service.statusSignal()).toBe('anonymous');
      expect(store[SESSION_WITNESS_KEY]).toBe('1');
      await waitFor(() => signalR.stopConnection.calls.any());
    });

    it('login pose le témoin', async () => {
      await import('../user/notification-signalr.service');
      service.login('a@b.com', 'pw').subscribe();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth/login')).flush({});
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush({ email: 'a@b.com', role: 'USER' });

      expect(store[SESSION_WITNESS_KEY]).toBe('1');
    });

    it('register pose le témoin', async () => {
      await import('../user/notification-signalr.service');
      service.register('a@b.com', 'pw', 'nick').subscribe();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth/register')).flush({});
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush({ email: 'a@b.com', role: 'USER' });

      expect(store[SESSION_WITNESS_KEY]).toBe('1');
    });

    it('logout purge le témoin', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      service.logout();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth/logout')).flush({});
      await waitFor(() => router.navigate.calls.any());

      expect(store[SESSION_WITNESS_KEY]).toBeUndefined();
    });
  });

  describe('refresh : rotation unique', () => {
    it('deux demandes concurrentes partagent un seul POST refresh', async () => {
      await import('../user/notification-signalr.service');
      const results: boolean[] = [];
      service.refresh().subscribe((v) => results.push(v));
      service.refresh().subscribe((v) => results.push(v));

      httpMock.expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/refresh')).flush({});
      httpMock.expectOne((r) => r.method === 'GET' && r.url.endsWith('/api/auth')).flush({ email: 'a@b.c', role: 'USER' });

      expect(results).toEqual([true, true]);
      await waitFor(() => signalR.startConnection.calls.any());
    });

    it('une fois terminée, une nouvelle demande relance un refresh', async () => {
      await import('../user/notification-signalr.service');
      service.refresh().subscribe();
      httpMock
        .expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/refresh'))
        .flush(null, { status: 401, statusText: 'Unauthorized' });

      service.refresh().subscribe();
      httpMock
        .expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/refresh'))
        .flush(null, { status: 401, statusText: 'Unauthorized' });
    });

    it('branche la réouverture de session sur le hub SignalR', async () => {
      await import('../user/notification-signalr.service');
      service.refresh().subscribe();
      httpMock.expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/refresh')).flush({});
      httpMock.expectOne((r) => r.method === 'GET' && r.url.endsWith('/api/auth')).flush({ email: 'a@b.c', role: 'USER' });
      await waitFor(() => signalR.useSessionRefresher.calls.any());

      const refresher = signalR.useSessionRefresher.calls.mostRecent().args[0];
      const pending = refresher();
      httpMock.expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/refresh')).flush({});
      httpMock.expectOne((r) => r.method === 'GET' && r.url.endsWith('/api/auth')).flush({ email: 'a@b.c', role: 'USER' });
      expect(await pending).toBeTrue();
    });
  });

  describe('refresh : échec', () => {
    it('met en anonyme et renvoie false si refresh rejette', async () => {
      await import('../user/notification-signalr.service');
      let result: boolean | undefined;
      service.refresh().subscribe((v) => (result = v));
      httpMock
        .expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/refresh'))
        .flush(null, { status: 401, statusText: 'Unauthorized' });
      expect(result).toBeFalse();
      expect(service.isLogged()).toBeFalse();
    });
  });

  describe('logout', () => {
    it('POST logout, passe en anonyme et redirige vers login', async () => {
      await import('../user/notification-signalr.service');
      // d abord authentifié
      seedWitness();
      service.init().subscribe();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush({ email: 'x@y.com', role: 'USER' });
      expect(service.isLogged()).toBeTrue();

      service.logout();
      httpMock.expectOne((r) => r.method === 'POST' && r.url.endsWith('/api/auth/logout')).flush({});
      await waitFor(() => router.navigate.calls.allArgs().some((a) => a[0]?.[2] === 'login'));
      expect(service.isLogged()).toBeFalse();
    });

    it('redirige même si le POST logout échoue', async () => {
      await import('../user/notification-signalr.service');
      service.logout();
      httpMock
        .expectOne((r) => r.url.endsWith('/api/auth/logout'))
        .flush(null, { status: 500, statusText: 'err' });
      await waitFor(() => router.navigate.calls.any());
      expect(router.navigate).toHaveBeenCalled();
    });
  });

  describe('rôles dérivés', () => {
    it('MODERATEUR : modérateur + moddeur, pas admin', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      service.init().subscribe();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush({ email: 'm@x.com', role: 'MODERATEUR' });
      expect(service.isModerator()).toBeTrue();
      expect(service.isModdeur()).toBeTrue();
      expect(service.isAdmin()).toBeFalse();
      expect(service.isSuperAdmin()).toBeFalse();
    });

    it('BANNED : compte gelé', async () => {
      await import('../user/notification-signalr.service');
      seedWitness();
      service.init().subscribe();
      httpMock.expectOne((r) => r.url.endsWith('/api/auth')).flush({
        email: 'b@x.com',
        role: 'BANNED',
        frozenReason: 'spam',
      });
      expect(service.isFrozenSignal()).toBeTrue();
      expect(service.frozenReasonSignal()).toBe('spam');
    });
  });
});
