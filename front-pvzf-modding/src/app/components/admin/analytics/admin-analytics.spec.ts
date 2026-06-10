import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { of, throwError } from 'rxjs';

import { AdminAnalytics } from './admin-analytics';
import { AdminRequest } from '../../../services/request/admin/admin-request';
import {
  AdminDistributions,
  AdminTraffic,
  ContentPoint,
  DailyCount,
  ReportsPoint,
} from '../../../models/admin/admin-stats.model';
import { commonTestProviders } from '../../../../testing/test-setup';

const SIGNUPS: DailyCount[] = [
  { day: '2026-06-01', value: 4 },
  { day: '2026-06-02', value: 6 },
  { day: '2026-06-03', value: 8 },
  { day: '2026-06-04', value: 10 },
];

const CONTENT: ContentPoint[] = [
  { day: '2026-06-01', topics: 2, comments: 5 },
  { day: '2026-06-02', topics: 3, comments: 7 },
];

const REPORTS: ReportsPoint[] = [
  { day: '2026-06-01', open: 1, resolved: 3 },
  { day: '2026-06-02', open: 2, resolved: 4 },
];

const DISTRIBUTIONS: AdminDistributions = {
  roles: [{ label: 'user', value: 100 }],
  statuses: [
    { label: 'active', value: 90 },
    { label: 'frozen', value: 6 },
    { label: 'banned', value: 4 },
  ],
  languages: [
    { label: 'en', value: 40 },
    { label: 'fr', value: 120 },
    { label: 'xx', value: 5 },
  ],
};

const TRAFFIC: AdminTraffic = {
  methods: [
    { method: 'POST', count: 500 },
    { method: 'DELETE', count: 30 },
  ],
  topEndpoints: [
    { method: 'POST', path: '/api/topics', hits: 300 },
    { method: 'PATCH', path: '/api/users/{id}', hits: 120 },
  ],
};

describe('AdminAnalytics (logic)', () => {
  let admin: jasmine.SpyObj<AdminRequest>;

  function build(browser = true): ComponentFixture<AdminAnalytics> {
    admin = jasmine.createSpyObj<AdminRequest>('AdminRequest', [
      'getStatsSignups',
      'getStatsContent',
      'getStatsReports',
      'getStatsDistributions',
      'getStatsTraffic',
    ]);
    admin.getStatsSignups.and.returnValue(of(SIGNUPS));
    admin.getStatsContent.and.returnValue(of(CONTENT));
    admin.getStatsReports.and.returnValue(of(REPORTS));
    admin.getStatsDistributions.and.returnValue(of(DISTRIBUTIONS));
    admin.getStatsTraffic.and.returnValue(of(TRAFFIC));

    TestBed.configureTestingModule({
      imports: [AdminAnalytics],
      providers: [
        ...commonTestProviders(),
        { provide: AdminRequest, useValue: admin },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
      ],
    });

    return TestBed.createComponent(AdminAnalytics);
  }

  afterEach(() => TestBed.resetTestingModule());

  it('should create', () => {
    const fixture = build();
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('SSR : aucune requête au démarrage', () => {
    const c = build(false).componentInstance;
    c.ngOnInit();
    expect(admin.getStatsContent).not.toHaveBeenCalled();
    expect(c.loading()).toBeTrue();
  });

  it('charge toutes les séries au démarrage (navigateur)', () => {
    const c = build().componentInstance;
    c.ngOnInit();
    expect(c.loading()).toBeFalse();
    expect(c.error()).toBeNull();
    expect(admin.getStatsContent).toHaveBeenCalledWith(14);
    expect(admin.getStatsTraffic).toHaveBeenCalledWith(14);
    expect(admin.getStatsSignups).toHaveBeenCalledWith(30);
  });

  it('agrège les KPI de tendance', () => {
    const c = build().componentInstance;
    c.ngOnInit();
    expect(c.signupsTotal()).toBe(28);
    expect(c.contentTotal()).toBe(17);
    expect(c.reportsTotal()).toBe(10);
    expect(c.languagesCount()).toBe(3);
    // fr (120) domine
    expect(c.topLanguage()).toBe('Français');
  });

  it('mappe statuts et méthodes vers les tons attendus', () => {
    const c = build().componentInstance;
    c.ngOnInit();
    const status = c.statusSlices();
    expect(status.find((s) => s.label === 'admin.charts.status.active')?.tone).toBe('success');
    expect(status.find((s) => s.label === 'admin.charts.status.banned')?.tone).toBe('danger');

    const methods = c.methodSlices();
    expect(methods.find((m) => m.label === 'POST')?.tone).toBe('success');
    expect(methods.find((m) => m.label === 'DELETE')?.tone).toBe('danger');
  });

  it('mappe les langues (code connu -> nom natif ; inconnu -> code en majuscules) et trie desc', () => {
    const c = build().componentInstance;
    c.ngOnInit();
    const langs = c.languageItems();
    expect(langs.map((l) => l.label)).toEqual(['Français', 'English', 'XX']);
    expect(langs[0].value).toBe(120);
  });

  it('expose le path en label et la méthode en meta pour les endpoints', () => {
    const c = build().componentInstance;
    c.ngOnInit();
    const eps = c.endpointItems();
    expect(eps[0]).toEqual(jasmine.objectContaining({ label: '/api/topics', value: 300, meta: 'POST' }));
    expect(c.methodPillClass('post')).toBe('method-pill m-POST');
  });

  it('setRange rebranche les séries temporelles', () => {
    const c = build().componentInstance;
    c.ngOnInit();
    admin.getStatsContent.calls.reset();
    c.setRange(30);
    expect(c.range()).toBe(30);
    expect(admin.getStatsContent).toHaveBeenCalledWith(30);
  });

  it('setRange est un no-op si la plage est inchangée', () => {
    const c = build().componentInstance;
    c.ngOnInit();
    admin.getStatsContent.calls.reset();
    c.setRange(14);
    expect(admin.getStatsContent).not.toHaveBeenCalled();
  });

  it('états vides quand les séries sont nulles', () => {
    const c = build().componentInstance;
    admin.getStatsContent.and.returnValue(of([]));
    admin.getStatsReports.and.returnValue(of([]));
    admin.getStatsDistributions.and.returnValue(
      of({ roles: [], statuses: [], languages: [] }),
    );
    admin.getStatsTraffic.and.returnValue(of({ methods: [], topEndpoints: [] }));
    c.ngOnInit();
    expect(c.contentEmpty()).toBeTrue();
    expect(c.reportsEmpty()).toBeTrue();
    expect(c.statusEmpty()).toBeTrue();
    expect(c.languagesEmpty()).toBeTrue();
    expect(c.methodsEmpty()).toBeTrue();
    expect(c.endpointsEmpty()).toBeTrue();
  });

  it('gère une erreur de chargement', () => {
    const c = build().componentInstance;
    admin.getStatsTraffic.and.returnValue(throwError(() => new Error('boom')));
    c.ngOnInit();
    expect(c.loading()).toBeFalse();
    expect(c.error()).toBe('admin.analytics.loadError');
  });

  it('rend les panneaux et les KPI après chargement', () => {
    const fixture = build();
    fixture.componentInstance.ngOnInit();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelectorAll('.adm-kpi').length).toBe(4);
    expect(host.querySelectorAll('app-group-bars').length).toBe(2);
    expect(host.querySelectorAll('app-donut').length).toBe(2);
    expect(host.querySelectorAll('app-bars-h').length).toBe(2);
  });
});
