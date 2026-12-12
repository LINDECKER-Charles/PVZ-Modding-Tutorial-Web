import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpRequest, provideHttpClient, withXhr } from '@angular/common/http';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { provideTranslateService, TranslateLoader } from '@ngx-translate/core';
import { of } from 'rxjs';

import { AdminUsers } from './admin-users';
import { activatedRouteStub } from '../../../../../testing/test-setup';
import { UserModel } from '../../../../models/user/user.model';

/**
 * Providers de test SANS rendu initial : on omet `fixture.detectChanges()` pour
 * piloter `ngOnInit` manuellement et flusher les requêtes via HttpTestingController.
 */
function configure(): void {
  TestBed.configureTestingModule({
    imports: [AdminUsers],
    providers: [
      provideHttpClient(withXhr()),
      provideHttpClientTesting(),
      provideRouter([]),
      { provide: ActivatedRoute, useValue: activatedRouteStub },
      provideTranslateService({
        fallbackLang: 'en',
        loader: { provide: TranslateLoader, useClass: class { getTranslation() { return of({}); } } },
      }),
    ],
  });
}

/**
 * Query param lu depuis l'URL : `AbstractRequestService.buildUrl` inline la
 * query string dans l'URL (pas de `HttpParams`), donc `req.params` est vide.
 */
function urlParam(req: HttpRequest<unknown>, key: string): string | null {
  return new URL(req.url).searchParams.get(key);
}

function makeUser(over: Partial<UserModel> = {}): UserModel {
  return {
    id: 1,
    username: 'alice',
    email: 'alice@pvz.test',
    slug: 'alice',
    isPublic: true,
    role: 'USER',
    isVerified: true,
    cardDust: 0,
    cardFragment: 0,
    ...over,
  } as UserModel;
}

describe('AdminUsers', () => {
  let component: AdminUsers;
  let fixture: ComponentFixture<AdminUsers>;
  let http: HttpTestingController;

  beforeEach(() => {
    configure();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminUsers);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    http.verify();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('charge la première page au démarrage et alimente users/total', () => {
    component.ngOnInit();
    const req = http.expectOne((r) => r.url.includes('admin') && urlParam(r, 'limit') === '20');
    expect(urlParam(req.request, 'offset')).toBe('0');
    req.flush({ items: [makeUser()], total: 1, limit: 20, offset: 0 });

    expect(component.users().length).toBe(1);
    expect(component.total()).toBe(1);
    expect(component.loading()).toBeFalse();
  });

  it('remonte une erreur de chargement', () => {
    component.ngOnInit();
    const req = http.expectOne((r) => urlParam(r, 'limit') === '20');
    req.flush('boom', { status: 500, statusText: 'Server Error' });
    expect(component.error()).toBeTruthy();
    expect(component.loading()).toBeFalse();
  });

  it('recule d une page si la page demandée est vide', () => {
    component.ngOnInit();
    // page 1 -> total 60 (3 pages de 20)
    http.expectOne((r) => urlParam(r, 'offset') === '0').flush({ items: new Array(20).fill(makeUser()), total: 60, limit: 20, offset: 0 });
    // aller page 3
    component.goToPage(3);
    http.expectOne((r) => urlParam(r, 'offset') === '40').flush({ items: [], total: 40, limit: 20, offset: 40 });
    // total tombe à 40 (2 pages) : on recule vers la dernière page peuplée
    const back = http.expectOne((r) => urlParam(r, 'offset') === '20');
    back.flush({ items: [makeUser()], total: 40, limit: 20, offset: 20 });
    expect(component.page()).toBe(2);
  });

  // ===== Helpers de mapping charte (logique pure) =====

  it('rolePillClass mappe les rôles sur les pills de la charte', () => {
    expect(component.rolePillClass('ADMIN')).toBe('role-admin');
    expect(component.rolePillClass('SUPER_ADMIN')).toBe('role-admin');
    expect(component.rolePillClass('MODDEUR')).toBe('role-moddeur');
    expect(component.rolePillClass('MODERATEUR')).toBe('role-moddeur');
    expect(component.rolePillClass('USER')).toBe('role-user');
    expect(component.rolePillClass('BANNED')).toBe('role-user');
  });

  it('statusPillClass distingue banni et actif', () => {
    expect(component.statusPillClass('BANNED')).toBe('st-banned');
    expect(component.statusPillClass('USER')).toBe('st-active');
  });

  it('statusLabelKey renvoie la clé i18n du statut', () => {
    expect(component.statusLabelKey('BANNED')).toBe('admin.userDetail.banned');
    expect(component.statusLabelKey('ADMIN')).toBe('admin.userDetail.active');
  });

  it('initial produit le monogramme à partir du nom puis de l email', () => {
    expect(component.initial(makeUser({ username: 'bob' }))).toBe('B');
    expect(component.initial(makeUser({ username: '', email: 'zoe@x' } as Partial<UserModel>))).toBe('Z');
  });

  it('totalPages borne à au moins 1', () => {
    component.total.set(0);
    expect(component.totalPages()).toBe(1);
    component.total.set(45);
    expect(component.totalPages()).toBe(3);
  });

  it('onPageSizeChange met à jour pageSize et recharge', () => {
    component.onPageSizeChange(50);
    expect(component.pageSize()).toBe(50);
    http.expectOne((r) => urlParam(r, 'limit') === '50').flush({ items: [], total: 0, limit: 50, offset: 0 });
  });
});
