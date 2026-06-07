import { TestBed } from '@angular/core/testing';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { firstValueFrom, Observable, of } from 'rxjs';

import { NoAuthGuard } from './no-auth.guard';
import { AuthService } from '../services/request/auth.service';

describe('NoAuthGuard', () => {
  const executeGuard: CanActivateFn = (...guardParameters) =>
    TestBed.runInInjectionContext(() => NoAuthGuard(...guardParameters));

  let authService: jasmine.SpyObj<Pick<AuthService, 'isLogged' | 'init'>>;
  let router: Pick<Router, 'createUrlTree'>;
  let redirectTree: UrlTree;

  beforeEach(() => {
    authService = jasmine.createSpyObj<Pick<AuthService, 'isLogged' | 'init'>>('AuthService', [
      'isLogged',
      'init'
    ]);
    redirectTree = {} as UrlTree;
    router = {
      createUrlTree: jasmine.createSpy('createUrlTree').and.returnValue(redirectTree)
    };

    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: authService },
        { provide: Router, useValue: router }
      ]
    });
  });

  it('redirects immediately when the auth state is already loaded', () => {
    authService.isLogged.and.returnValue(true);

    const result = executeGuard({} as never, {} as never) as UrlTree;

    expect(authService.init).not.toHaveBeenCalled();
    expect(router.createUrlTree).toHaveBeenCalledWith(['/profil']);
    expect(result).toBe(redirectTree);
  });

  it('redirects after restoring the session on a guest-only page', async () => {
    authService.isLogged.and.returnValue(false);
    authService.init.and.returnValue(of({ email: 'test@example.com', role: 'USER' }));

    const result = await firstValueFrom(
      executeGuard({} as never, {} as never) as Observable<boolean | UrlTree>
    );

    expect(authService.init).toHaveBeenCalled();
    expect(router.createUrlTree).toHaveBeenCalledWith(['/profil']);
    expect(result).toBe(redirectTree);
  });

  it('allows access when no session can be restored', async () => {
    authService.isLogged.and.returnValue(false);
    authService.init.and.returnValue(of(false));

    const result = await firstValueFrom(
      executeGuard({} as never, {} as never) as Observable<boolean | UrlTree>
    );

    expect(result).toBeTrue();
  });
});
