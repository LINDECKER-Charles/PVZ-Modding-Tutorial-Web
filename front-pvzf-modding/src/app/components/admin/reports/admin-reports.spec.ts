import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { of, throwError } from 'rxjs';

import { AdminReports } from './admin-reports';
import { ModerationService } from '../../../services/request/moderation/moderation.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { ReportItem } from '../../../models/moderation/moderation.model';
import { PagedResult } from '../../../models/interface/paged';
import { ServiceResult } from '../../../models/user/friend.model';
import { pageHeadingIssues } from '../../../../testing/page-heading';

function makeReport(over: Partial<ReportItem> = {}): ReportItem {
  return {
    id: 1, targetType: 'topic', targetId: 10, targetLink: 'topic-slug',
    reason: 'spam', status: 'open',
    reporter: { id: 2, username: 'Rep', slug: 'rep', role: 'USER' } as unknown as ReportItem['reporter'],
    createdAt: '2026-01-01T00:00:00Z',
    ...over,
  } as ReportItem;
}

describe('AdminReports (logic)', () => {
  let moderation: jasmine.SpyObj<ModerationService>;
  let toaster: jasmine.SpyObj<ToastService>;

  function build(browser = true): AdminReports {
    moderation = jasmine.createSpyObj<ModerationService>('ModerationService', [
      'getReports', 'resolveReport', 'rejectReport',
    ]);
    moderation.getReports.and.returnValue(of({ items: [makeReport()], total: 1 } as unknown as PagedResult<ReportItem>));
    moderation.resolveReport.and.returnValue(of({} as ServiceResult));
    moderation.rejectReport.and.returnValue(of({} as ServiceResult));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);

    TestBed.configureTestingModule({
      imports: [AdminReports],
      providers: [
        ...commonTestProviders(),
        { provide: ModerationService, useValue: moderation },
        { provide: ToastService, useValue: toaster },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
      ],
    });

    return TestBed.createComponent(AdminReports).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== init =====

  it('SSR : aucune requête', () => {
    const c = build(false);
    c.ngOnInit();
    expect(moderation.getReports).not.toHaveBeenCalled();
  });

  it('charge la file avec le statut open par défaut', () => {
    const c = build();
    c.ngOnInit();
    expect(moderation.getReports).toHaveBeenCalledWith(1, 20, 'open', undefined);
    expect(c.reports().length).toBe(1);
    expect(c.total()).toBe(1);
    expect(c.loading()).toBeFalse();
  });

  it('gère l erreur de chargement', () => {
    const c = build();
    moderation.getReports.and.returnValue(throwError(() => ({})));
    c.ngOnInit();
    expect(c.error()).toBeTruthy();
  });

  // ===== filtres =====

  it('setTypeFilter et setStatusFilter rechargent en page 1 (« all » => undefined)', () => {
    const c = build();
    c.ngOnInit();
    c.page.set(3);
    c.setTypeFilter('comment');
    expect(c.typeFilter()).toBe('comment');
    expect(c.page()).toBe(1);
    expect(moderation.getReports).toHaveBeenCalledWith(1, 20, 'open', 'comment');

    c.setStatusFilter('all');
    expect(moderation.getReports).toHaveBeenCalledWith(1, 20, undefined, 'comment');
  });

  it('setTypeFilter no-op si inchangé', () => {
    const c = build();
    c.ngOnInit();
    moderation.getReports.calls.reset();
    c.setTypeFilter('all');
    expect(moderation.getReports).not.toHaveBeenCalled();
  });

  // ===== computed =====

  it('computeds de pagination et vide', () => {
    const c = build();
    c.total.set(45);
    c.page.set(2);
    expect(c.totalPages()).toBe(3);
    expect(c.rangeFrom()).toBe(21);
    expect(c.rangeTo()).toBe(40);
    c.total.set(0);
    expect(c.rangeFrom()).toBe(0);
    c.loading.set(false);
    c.reports.set([]);
    expect(c.isEmpty()).toBeTrue();
  });

  it('goToPage borne et ignore la page courante', () => {
    const c = build();
    c.ngOnInit();
    c.total.set(100);
    moderation.getReports.calls.reset();
    c.goToPage(0); // < 1
    c.goToPage(1); // courante
    expect(moderation.getReports).not.toHaveBeenCalled();
    c.goToPage(2);
    expect(c.page()).toBe(2);
  });

  // ===== navigation cible =====

  it('targetCommands selon le type de cible', () => {
    const c = build();
    expect(c.targetCommands(makeReport({ targetType: 'topic', targetLink: 'slug' }))).toEqual(['/forum', 'slug']);
    expect(c.targetCommands(makeReport({ targetType: 'comment', targetLink: 'slug#comment-3' }))).toEqual(['/forum', 'slug']);
    expect(c.targetCommands(makeReport({ targetType: 'message', targetLink: '7' }))).toEqual(['/messages', '7']);
    expect(c.targetCommands(makeReport({ targetLink: null }))).toBeNull();
  });

  it('targetFragment extrait l ancre commentaire', () => {
    const c = build();
    expect(c.targetFragment(makeReport({ targetType: 'comment', targetLink: 'slug#comment-3' }))).toBe('comment-3');
    expect(c.targetFragment(makeReport({ targetType: 'topic', targetLink: 'slug' }))).toBeUndefined();
  });

  // ===== traitement =====

  it('openResolve / openReject / cancelAction', () => {
    const c = build();
    const r = makeReport();
    c.openResolve(r);
    expect(c.pendingAction()?.kind).toBe('resolve');
    c.cancelAction();
    expect(c.pendingAction()).toBeNull();
    c.openReject(r);
    expect(c.pendingAction()?.kind).toBe('reject');
  });

  it('cancelAction bloqué pendant le traitement', () => {
    const c = build();
    c.openResolve(makeReport());
    c.processing.set(true);
    c.cancelAction();
    expect(c.pendingAction()).not.toBeNull();
  });

  it('modalTitle / modalConfirmLabel selon l action', () => {
    const c = build();
    expect(c.modalTitle()).toBe('');
    c.openResolve(makeReport());
    expect(c.modalTitle()).toBe('admin.reports.resolveTitle');
    expect(c.modalConfirmLabel()).toBe('admin.reports.resolve');
    c.openReject(makeReport());
    expect(c.modalConfirmLabel()).toBe('admin.reports.reject');
  });

  it('confirmAction résout, toaste et recharge', async () => {
    const c = build();
    c.ngOnInit();
    c.openResolve(makeReport({ id: 5 }));
    await c.confirmAction(' note ');
    expect(moderation.resolveReport).toHaveBeenCalledWith(5, 'note');
    expect(toaster.success).toHaveBeenCalled();
    expect(c.pendingAction()).toBeNull();
    expect(c.processing()).toBeFalse();
  });

  it('confirmAction rejette avec note vide => undefined', async () => {
    const c = build();
    c.ngOnInit();
    c.openReject(makeReport({ id: 5 }));
    await c.confirmAction('   ');
    expect(moderation.rejectReport).toHaveBeenCalledWith(5, undefined);
  });

  it('confirmAction remonte l erreur', async () => {
    const c = build();
    c.ngOnInit();
    c.openResolve(makeReport({ id: 5 }));
    moderation.resolveReport.and.returnValue(throwError(() => ({ error: { message: 'act-fail' } })));
    await c.confirmAction('');
    expect(toaster.error).toHaveBeenCalledWith('act-fail');
    expect(c.processing()).toBeFalse();
  });

  it('confirmAction recule d une page si on vide la dernière', async () => {
    const c = build();
    c.ngOnInit();
    c.page.set(2);
    c.reports.set([makeReport({ id: 5 })]); // 1 seul item
    c.openResolve(makeReport({ id: 5 }));
    await c.confirmAction('');
    expect(c.page()).toBe(1);
  });

  // ===== helpers =====

  it('reporterName retombe sur slug', () => {
    const c = build();
    expect(c.reporterName({ username: ' ', slug: 's' } as unknown as ReportItem['reporter'])).toBe('s');
    expect(c.reporterName({ username: 'U', slug: 's' } as unknown as ReportItem['reporter'])).toBe('U');
  });

  it('trackReport renvoie l id', () => {
    const c = build();
    expect(c.trackReport(0, makeReport({ id: 9 }))).toBe(9);
  });

  it('rend un h1 unique, cible du aria-labelledby du main', () => {
    build();
    const fixture = TestBed.createComponent(AdminReports);
    fixture.detectChanges();
    expect(pageHeadingIssues(fixture.nativeElement as HTMLElement)).toEqual([]);
  });
});
