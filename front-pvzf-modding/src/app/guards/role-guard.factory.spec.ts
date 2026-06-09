import { TestBed } from '@angular/core/testing';
import { Router, UrlTree } from '@angular/router';
import { of } from 'rxjs';
import { firstValueFrom, isObservable } from 'rxjs';

import { roleGuard } from './role-guard.factory';
import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';

describe('roleGuard', () => {
  let auth: jasmine.SpyObj<Pick<AuthService, 'isLogged' | 'isModdeur' | 'ensureSession'>>;
  let router: Router;

  function setup(): void {
    auth = jasmine.createSpyObj('AuthService', ['isLogged', 'isModdeur', 'ensureSession']);
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: auth },
        { provide: LanguageService, useValue: { current: () => 'fr' } },
      ],
    });
    router = TestBed.inject(Router);
  }

  const denied = (lang: string) => ['/', lang];
  const unauthed = (lang: string) => ['/', lang, 'login'];

  function run(opts: Parameters<typeof roleGuard>[0]) {
    const guard = roleGuard(opts);
    return TestBed.runInInjectionContext(() => guard({} as never, {} as never));
  }

  it('fast-path synchrone : logge + role satisfait -> true sans ensureSession', () => {
    setup();
    auth.isLogged.and.returnValue(true);
    auth.isModdeur.and.returnValue(true);

    const result = run({ requireRole: (a) => a.isModdeur(), redirectWhenDenied: denied });

    expect(result).toBeTrue();
    expect(auth.ensureSession).not.toHaveBeenCalled();
  });

  it('non logge (fast-path echoue) -> ensureSession ; session false -> redirect unauthed', async () => {
    setup();
    auth.isLogged.and.returnValue(false);
    auth.isModdeur.and.returnValue(true);
    auth.ensureSession.and.returnValue(of(false) as never);

    const result = run({
      requireRole: (a) => a.isModdeur(),
      redirectWhenDenied: denied,
      redirectWhenUnauthed: unauthed,
    });

    expect(isObservable(result)).toBeTrue();
    const tree = (await firstValueFrom(result as never)) as UrlTree;
    expect(tree).toEqual(router.createUrlTree(['/', 'fr', 'login']));
  });

  it('session ok mais role refuse -> redirect denied', async () => {
    setup();
    auth.isLogged.and.returnValue(false);
    auth.isModdeur.and.returnValue(false);
    auth.ensureSession.and.returnValue(of({ id: 1 }) as never);

    const result = run({ requireRole: (a) => a.isModdeur(), redirectWhenDenied: denied });
    const tree = (await firstValueFrom(result as never)) as UrlTree;
    expect(tree).toEqual(router.createUrlTree(['/', 'fr']));
  });

  it('session ok et role satisfait via ensureSession -> true', async () => {
    setup();
    auth.isLogged.and.returnValue(false);
    auth.isModdeur.and.returnValue(true);
    auth.ensureSession.and.returnValue(of({ id: 1 }) as never);

    const result = run({ requireRole: (a) => a.isModdeur(), redirectWhenDenied: denied });
    expect(await firstValueFrom(result as never)).toBeTrue();
  });

  it('sans requireRole : seule la connexion est requise', async () => {
    setup();
    auth.isLogged.and.returnValue(true);

    const result = run({ redirectWhenDenied: denied });
    expect(result).toBeTrue();
  });

  it('redirectWhenUnauthed absent -> repli sur redirectWhenDenied', async () => {
    setup();
    auth.isLogged.and.returnValue(false);
    auth.ensureSession.and.returnValue(of(false) as never);

    const result = run({ redirectWhenDenied: denied });
    const tree = (await firstValueFrom(result as never)) as UrlTree;
    expect(tree).toEqual(router.createUrlTree(['/', 'fr']));
  });
});
