import { TestBed } from '@angular/core/testing';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { firstValueFrom, Observable, of } from 'rxjs';

import { NoAuthGuard } from './no-auth.guard';
import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';

describe('NoAuthGuard', () => {
  const executeGuard: CanActivateFn = (...guardParameters) =>
    TestBed.runInInjectionContext(() => NoAuthGuard(...guardParameters));

  let authService: jasmine.SpyObj<Pick<AuthService, 'isLogged' | 'ensureSession'>>;
  let router: Pick<Router, 'createUrlTree'>;
  let redirectTree: UrlTree;

  beforeEach(() => {
    authService = jasmine.createSpyObj<Pick<AuthService, 'isLogged' | 'ensureSession'>>('AuthService', [
      'isLogged',
      'ensureSession'
    ]);
    redirectTree = {} as UrlTree;
    router = {
      createUrlTree: jasmine.createSpy('createUrlTree').and.returnValue(redirectTree)
    };

    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: authService },
        { provide: Router, useValue: router },
        { provide: LanguageService, useValue: { current: () => 'en' } }
      ]
    });
  });

  it('redirects immediately when the auth state is already loaded', () => {
    authService.isLogged.and.returnValue(true);

    const result = executeGuard({} as never, {} as never) as UrlTree;

    expect(authService.ensureSession).not.toHaveBeenCalled();
    expect(router.createUrlTree).toHaveBeenCalledWith(['/', 'en', 'profil']);
    expect(result).toBe(redirectTree);
  });

  it('redirects after restoring the session on a guest-only page', async () => {
    authService.isLogged.and.returnValue(false);
    authService.ensureSession.and.returnValue(of({ email: 'test@example.com', role: 'USER' }) as any);

    const result = await firstValueFrom(
      executeGuard({} as never, {} as never) as Observable<boolean | UrlTree>
    );

    expect(authService.ensureSession).toHaveBeenCalled();
    expect(router.createUrlTree).toHaveBeenCalledWith(['/', 'en', 'profil']);
    expect(result).toBe(redirectTree);
  });

  it('allows access when no session can be restored', async () => {
    authService.isLogged.and.returnValue(false);
    authService.ensureSession.and.returnValue(of(false) as any);

    const result = await firstValueFrom(
      executeGuard({} as never, {} as never) as Observable<boolean | UrlTree>
    );

    expect(result).toBeTrue();
  });
});
