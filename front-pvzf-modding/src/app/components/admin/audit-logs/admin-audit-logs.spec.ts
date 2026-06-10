import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';

import { AdminAuditLogs } from './admin-audit-logs';
import { AdminRequest } from '../../../services/request/admin/admin-request';
import { AuditLogPage } from '../../../models/audit/audit-log.model';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('AdminAuditLogs (logic)', () => {
  let admin: jasmine.SpyObj<AdminRequest>;

  function build(opts: { browser?: boolean; userId?: string } = {}): AdminAuditLogs {
    const { browser = true, userId } = opts;
    admin = jasmine.createSpyObj<AdminRequest>('AdminRequest', ['getAuditLogs']);
    admin.getAuditLogs.and.returnValue(of({ entries: [{ id: 1 }], hasMore: true } as unknown as AuditLogPage));

    TestBed.configureTestingModule({
      imports: [AdminAuditLogs],
      providers: [
        ...commonTestProviders(),
        { provide: AdminRequest, useValue: admin },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(userId ? { userId } : {}) } } },
      ],
    });

    return TestBed.createComponent(AdminAuditLogs).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('SSR : aucune requête', () => {
    const c = build({ browser: false });
    c.ngOnInit();
    expect(admin.getAuditLogs).not.toHaveBeenCalled();
  });

  it('charge les logs et applique le filtre userId de la route', () => {
    const c = build({ userId: '42' });
    c.ngOnInit();
    expect(c.userIdFilter).toBe(42);
    const q = admin.getAuditLogs.calls.mostRecent().args[0]!;
    expect(q.userId).toBe(42);
    expect(c.entries().length).toBe(1);
    expect(c.hasMore()).toBeTrue();
  });

  it('construit la requête avec tous les filtres actifs', () => {
    const c = build();
    c.actionFilter = '  ban  ';
    c.methodsFilter = ['POST', 'DELETE'];
    c.pathFilter = '/api/x';
    c.ipFilter = '1.2.3.4';
    c.statusFilter = 500;
    c.fromFilter = '2026-01-01';
    c.toFilter = '2026-02-01';
    c.search();
    const q = admin.getAuditLogs.calls.mostRecent().args[0]!;
    expect(q.action).toBe('ban');
    expect(q.methods).toEqual(['POST', 'DELETE']);
    expect(q.path).toBe('/api/x');
    expect(q.ip).toBe('1.2.3.4');
    expect(q.status).toBe(500);
    expect(q.from).toContain('2026');
    expect(q.to).toContain('2026');
  });

  it('search réinitialise la page', () => {
    const c = build();
    c.pageIndex = 5;
    c.search();
    expect(c.pageIndex).toBe(0);
  });

  it('resetFilters vide tous les filtres et relance', () => {
    const c = build();
    c.userIdFilter = 1;
    c.actionFilter = 'x';
    c.methodsFilter = ['POST'];
    c.statusFilter = 404;
    c.resetFilters();
    expect(c.userIdFilter).toBeNull();
    expect(c.actionFilter).toBe('');
    expect(c.methodsFilter).toEqual([]);
    expect(c.statusFilter).toBeNull();
  });

  it('toggleMethod / isMethodSelected', () => {
    const c = build();
    c.toggleMethod('POST');
    expect(c.isMethodSelected('POST')).toBeTrue();
    c.toggleMethod('POST');
    expect(c.isMethodSelected('POST')).toBeFalse();
  });

  it('pagination : nextPage / previousPage respectent hasMore et loading', () => {
    const c = build();
    c.ngOnInit(); // hasMore true
    c.nextPage();
    expect(c.pageIndex).toBe(1);
    c.previousPage();
    expect(c.pageIndex).toBe(0);
    c.previousPage(); // pageIndex 0 => no-op
    expect(c.pageIndex).toBe(0);
  });

  it('nextPage no-op si pas de page suivante', () => {
    const c = build();
    admin.getAuditLogs.and.returnValue(of({ entries: [], hasMore: false } as unknown as AuditLogPage));
    c.ngOnInit();
    c.nextPage();
    expect(c.pageIndex).toBe(0);
  });

  it('onPageSizeChange réinitialise la page', () => {
    const c = build();
    c.pageIndex = 3;
    c.onPageSizeChange();
    expect(c.pageIndex).toBe(0);
  });

  it('statusClass mappe les paliers', () => {
    const c = build();
    expect(c.statusClass(null)).toBe('status-pill-off');
    expect(c.statusClass(503)).toBe('status-pill-danger');
    expect(c.statusClass(404)).toBe('status-pill-warning');
    expect(c.statusClass(200)).toBe('');
  });

  it('gère l erreur de chargement', () => {
    const c = build();
    admin.getAuditLogs.and.returnValue(throwError(() => ({ error: { message: 'log-fail' } })));
    c.ngOnInit();
    expect(c.error()).toBe('log-fail');
    expect(c.entries()).toEqual([]);
    expect(c.hasMore()).toBeFalse();
  });
});
