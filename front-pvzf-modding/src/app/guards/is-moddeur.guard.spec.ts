import { TestBed } from '@angular/core/testing';
import { Router, UrlTree } from '@angular/router';
import { firstValueFrom, of } from 'rxjs';

import { isModdeurGuard } from './is-moddeur.guard';
import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';

describe('isModdeurGuard', () => {
  let auth: jasmine.SpyObj<Pick<AuthService, 'isLogged' | 'isModdeur' | 'ensureSession'>>;
  let router: Router;

  beforeEach(() => {
    auth = jasmine.createSpyObj('AuthService', ['isLogged', 'isModdeur', 'ensureSession']);
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: auth },
        { provide: LanguageService, useValue: { current: () => 'fr' } },
      ],
    });
    router = TestBed.inject(Router);
  });

  const run = () =>
    TestBed.runInInjectionContext(() => isModdeurGuard({} as never, {} as never));

  it('moddeur connecte -> true', () => {
    auth.isLogged.and.returnValue(true);
    auth.isModdeur.and.returnValue(true);
    expect(run()).toBeTrue();
  });

  it('non connecte -> redirect /:lang/login', async () => {
    auth.isLogged.and.returnValue(false);
    auth.isModdeur.and.returnValue(false);
    auth.ensureSession.and.returnValue(of(false) as never);
    const tree = (await firstValueFrom(run() as never)) as UrlTree;
    expect(tree).toEqual(router.createUrlTree(['/', 'fr', 'login']));
  });

  it('connecte sans le role -> redirect racine /:lang', async () => {
    auth.isLogged.and.returnValue(false);
    auth.isModdeur.and.returnValue(false);
    auth.ensureSession.and.returnValue(of({ id: 1 }) as never);
    const tree = (await firstValueFrom(run() as never)) as UrlTree;
    expect(tree).toEqual(router.createUrlTree(['/', 'fr']));
  });
});
