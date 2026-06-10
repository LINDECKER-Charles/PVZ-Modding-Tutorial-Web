import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { AdminDashboard } from './admin-dashboard';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('AdminDashboard', () => {
  let component: AdminDashboard;
  let fixture: ComponentFixture<AdminDashboard>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminDashboard],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(AdminDashboard);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  /** Répond aux 4 requêtes déclenchées au init (overview + signups + distributions + recent). */
  function flushInitialRequests(): void {
    httpMock.match((r) => r.url.includes('/admin/stats/overview'))
      .forEach((req) =>
        req.flush({
          totalUsers: 482, newUsers7d: 12, verified: 350, verifiedPct: 73,
          banned: 9, bannedPct: 1.9, frozen: 4, staff: 8, moddeurs: 5,
          onlineNow: 14, topics: 1284, comments: 9417, reportsOpen: 5, storageMo: 7.0,
        }),
      );
    httpMock.match((r) => r.url.includes('/admin/stats/signups'))
      .forEach((req) => req.flush([{ day: '2026-06-08', value: 6 }, { day: '2026-06-09', value: 9 }]));
    httpMock.match((r) => r.url.includes('/admin/stats/distributions'))
      .forEach((req) =>
        req.flush({
          roles: [{ label: 'user', value: 470 }, { label: 'moddeur', value: 5 }, { label: 'admin', value: 3 }],
          statuses: [], languages: [],
        }),
      );
    httpMock.match((r) => r.url.includes('/admin') && !r.url.includes('/admin/stats/'))
      .forEach((req) =>
        req.flush({
          items: [{ username: 'charles', email: 'c@e.fr', slug: 'c', isPublic: true, role: 'ADMIN', isVerified: true, cardDust: 0, cardFragment: 0 }],
          total: 1, limit: 6, offset: 0,
        }),
      );
  }

  afterEach(() => httpMock.verify());

  it('should create', () => {
    flushInitialRequests();
    expect(component).toBeTruthy();
  });

  it('peuple overview / inscriptions / rôles / récents au init', () => {
    flushInitialRequests();
    expect(component.loading()).toBeFalse();
    expect(component.error()).toBeFalse();
    expect(component.overview()?.totalUsers).toBe(482);
    expect(component.signupPoints().length).toBe(2);
    expect(component.roleSlices().length).toBe(3);
    expect(component.recentUsers().length).toBe(1);
  });

  it('passe en erreur si une requête échoue', () => {
    // forkJoin : la 1re erreur annule les autres requêtes en vol — on ne flushe
    // que la première (flusher une requête annulée jette).
    const [first] = httpMock.match(() => true);
    first.flush('err', { status: 500, statusText: 'Server Error' });
    expect(component.error()).toBeTrue();
    expect(component.loading()).toBeFalse();
  });

  it('mappe les rôles serveur sur les classes/labels de pill', () => {
    flushInitialRequests();
    expect(component.roleClass('SUPER_ADMIN')).toBe('role-admin');
    expect(component.roleClass('MODDEUR')).toBe('role-moddeur');
    expect(component.roleClass('USER')).toBe('role-user');
    expect(component.roleLabelKey('ADMIN')).toBe('admin.charts.roles.admin');
  });
});
