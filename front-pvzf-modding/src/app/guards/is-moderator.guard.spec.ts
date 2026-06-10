import { TestBed } from '@angular/core/testing';
import { Router, UrlTree } from '@angular/router';
import { firstValueFrom, of } from 'rxjs';

import { isModeratorGuard } from './is-moderator.guard';
import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';

describe('isModeratorGuard', () => {
  let auth: jasmine.SpyObj<Pick<AuthService, 'isLogged' | 'isModerator' | 'ensureSession'>>;
  let router: Router;

  beforeEach(() => {
    auth = jasmine.createSpyObj('AuthService', ['isLogged', 'isModerator', 'ensureSession']);
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: auth },
        { provide: LanguageService, useValue: { current: () => 'en' } },
      ],
    });
    router = TestBed.inject(Router);
  });

  const run = () =>
    TestBed.runInInjectionContext(() => isModeratorGuard({} as never, {} as never));

  it('moderateur connecte -> true', () => {
    auth.isLogged.and.returnValue(true);
    auth.isModerator.and.returnValue(true);
    expect(run()).toBeTrue();
  });

  it('non connecte -> redirect /:lang/login', async () => {
    auth.isLogged.and.returnValue(false);
    auth.isModerator.and.returnValue(false);
    auth.ensureSession.and.returnValue(of(false) as never);
    const tree = (await firstValueFrom(run() as never)) as UrlTree;
    expect(tree).toEqual(router.createUrlTree(['/', 'en', 'login']));
  });

  it('connecte sans le role -> redirect racine /:lang', async () => {
    auth.isLogged.and.returnValue(false);
    auth.isModerator.and.returnValue(false);
    auth.ensureSession.and.returnValue(of({ id: 1 }) as never);
    const tree = (await firstValueFrom(run() as never)) as UrlTree;
    expect(tree).toEqual(router.createUrlTree(['/', 'en']));
  });
});
