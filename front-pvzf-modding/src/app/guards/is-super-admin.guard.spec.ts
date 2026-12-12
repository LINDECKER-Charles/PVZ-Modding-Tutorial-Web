import { TestBed } from '@angular/core/testing';
import { Router, UrlTree } from '@angular/router';
import { firstValueFrom, of } from 'rxjs';

import { isSuperAdminGuard } from './is-super-admin.guard';
import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';

describe('isSuperAdminGuard', () => {
  let auth: jasmine.SpyObj<Pick<AuthService, 'isLogged' | 'isSuperAdmin' | 'ensureSession'>>;

  beforeEach(() => {
    auth = jasmine.createSpyObj('AuthService', ['isLogged', 'isSuperAdmin', 'ensureSession']);
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: auth },
        { provide: LanguageService, useValue: { current: () => 'fr' } },
      ],
    });
  });

  const run = () => TestBed.runInInjectionContext(() => isSuperAdminGuard({} as never, {} as never));

  it('super-admin connecté : accès', () => {
    auth.isLogged.and.returnValue(true);
    auth.isSuperAdmin.and.returnValue(true);

    expect(run()).toBeTrue();
  });

  it('admin sans super-admin : renvoyé à la racine localisée', async () => {
    auth.isLogged.and.returnValue(true);
    auth.isSuperAdmin.and.returnValue(false);
    auth.ensureSession.and.returnValue(of({ id: 1 }) as never);

    const tree = (await firstValueFrom(run() as never)) as UrlTree;

    expect(tree).toEqual(TestBed.inject(Router).createUrlTree(['/', 'fr']));
  });

  it('non connecté : renvoyé à la connexion', async () => {
    auth.isLogged.and.returnValue(false);
    auth.ensureSession.and.returnValue(of(false) as never);

    const tree = (await firstValueFrom(run() as never)) as UrlTree;

    expect(tree).toEqual(TestBed.inject(Router).createUrlTree(['/', 'fr', 'login']));
  });
});
