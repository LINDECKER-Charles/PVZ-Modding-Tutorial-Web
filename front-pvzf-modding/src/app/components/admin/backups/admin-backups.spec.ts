import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';

import { AdminBackups } from './admin-backups';
import { BackupRequest } from '../../../services/request/admin/backup-request';
import { BackupRunState, BackupStatus } from '../../../models/admin/backups.model';
import { commonTestProviders } from '../../../../testing/test-setup';

function makeStatus(overrides: Partial<BackupStatus> = {}): BackupStatus {
  return {
    configured: true,
    nightlyEnabled: true,
    nightlyDatabase: false,
    environment: 'prod',
    bucket: 'pvzf-sauvegardes',
    scheduleHourUtc: 3,
    retentionDays: 30,
    lateAfterHours: 26,
    database: { lastSuccessAt: '2026-12-12T02:05:00Z', source: 'infra_vps', bytes: 4096, ageHours: 2, late: false },
    media: { lastSuccessAt: null, source: null, bytes: null, ageHours: null, late: true },
    run: { running: false, trigger: null, startedAt: null, lastRun: null },
    archives: [
      { key: 'prod/2026/12/20261212T030000Z-nuit-medias.tar.gz.age', content: 'media', trigger: 'nightly', bytes: 2048, createdAt: '2026-12-12T03:00:00Z' },
    ],
    journal: [
      { id: 1, base: 'pvzf', step: 'backup', startedAt: '2026-12-12T02:00:00Z', finishedAt: '2026-12-12T02:05:00Z', succeeded: true, bytesRead: 4096, bytesAdded: 100, repositoryBytes: null, detail: null },
    ],
    lastRestoreCheckAt: null,
    storeError: null,
    ...overrides,
  };
}

const RUNNING: BackupRunState = { running: true, trigger: 'manual', startedAt: '2026-12-12T12:00:00Z', lastRun: null };

describe('AdminBackups', () => {
  let request: jasmine.SpyObj<BackupRequest>;

  function build(browser = true): AdminBackups {
    request = jasmine.createSpyObj<BackupRequest>('BackupRequest', ['getStatus', 'runSnapshot']);
    request.getStatus.and.returnValue(of(makeStatus()));
    request.runSnapshot.and.returnValue(of(RUNNING));

    TestBed.configureTestingModule({
      imports: [AdminBackups],
      providers: [
        ...commonTestProviders(),
        { provide: BackupRequest, useValue: request },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
      ],
    });
    return TestBed.createComponent(AdminBackups).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('SSR : aucune requête', () => {
    const c = build(false);
    c.ngOnInit();
    expect(request.getStatus).not.toHaveBeenCalled();
  });

  it('charge l état et calcule les tons de fraîcheur', () => {
    const c = build();
    c.ngOnInit();

    expect(c.loading()).toBeFalse();
    expect(c.freshnessCards().length).toBe(2);
    expect(c.freshnessTone(c.status()!.database)).toBe('success');
    expect(c.freshnessTone(c.status()!.media)).toBe('warning');
    expect(c.freshnessTone({ ...c.status()!.database, late: true })).toBe('danger');
    expect(c.canTrigger()).toBeTrue();
  });

  it('erreur de chargement : message traduit', () => {
    const c = build();
    request.getStatus.and.returnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    c.ngOnInit();

    expect(c.error()).toBe('admin.backups.loadError');
  });

  it('non configuré : déclenchement impossible', () => {
    const c = build();
    request.getStatus.and.returnValue(of(makeStatus({ configured: false })));
    c.ngOnInit();
    c.trigger();

    expect(c.canTrigger()).toBeFalse();
    expect(request.runSnapshot).not.toHaveBeenCalled();
  });

  it('déclenche, suit la passe puis annonce la réussite', fakeAsync(() => {
    const c = build();
    c.ngOnInit();
    c.trigger();

    expect(request.runSnapshot).toHaveBeenCalledTimes(1);
    expect(c.running()).toBeTrue();
    expect(c.canTrigger()).toBeFalse();

    request.getStatus.and.returnValue(of(makeStatus({
      run: {
        running: false, trigger: null, startedAt: null,
        lastRun: { trigger: 'manual', startedAt: '2026-12-12T12:00:00Z', finishedAt: '2026-12-12T12:00:09Z', succeeded: true, archives: 2, bytes: 6144, pruned: 0, error: null },
      },
    })));
    tick(AdminBackups.POLL_MS);

    expect(c.running()).toBeFalse();
    expect(c.lastRunTone()).toBe('success');
    expect(c.notice()).toEqual({ tone: 'success', text: 'admin.backups.snapshotDone' });

    tick(AdminBackups.POLL_MS * 3);
    expect(request.getStatus).toHaveBeenCalledTimes(2);
  }));

  it('passe en échec : annonce l erreur', fakeAsync(() => {
    const c = build();
    c.ngOnInit();
    c.trigger();

    request.getStatus.and.returnValue(of(makeStatus({
      run: {
        running: false, trigger: null, startedAt: null,
        lastRun: { trigger: 'manual', startedAt: '2026-12-12T12:00:00Z', finishedAt: '2026-12-12T12:00:02Z', succeeded: false, archives: 0, bytes: 0, pruned: 0, error: 'pg_dump a échoué' },
      },
    })));
    tick(AdminBackups.POLL_MS);

    expect(c.lastRunTone()).toBe('danger');
    expect(c.notice()?.tone).toBe('danger');
  }));

  it('409 : passe déjà en cours', () => {
    const c = build();
    c.ngOnInit();
    request.runSnapshot.and.returnValue(throwError(() => new HttpErrorResponse({ status: 409 })));
    c.trigger();

    expect(c.notice()).toEqual({ tone: 'danger', text: 'admin.backups.snapshotBusy' });
    expect(c.triggering()).toBeFalse();
  });

  it('passe déjà en cours au chargement : suivie sans annonce', fakeAsync(() => {
    const c = build();
    request.getStatus.and.returnValue(of(makeStatus({ run: RUNNING })));
    c.ngOnInit();
    expect(c.lastRunTone()).toBe('info');

    request.getStatus.and.returnValue(of(makeStatus()));
    tick(AdminBackups.POLL_MS);

    expect(c.running()).toBeFalse();
    expect(c.notice()).toBeNull();
  }));

  it('rend les tables et les textes via l i18n, sans émoji', () => {
    request = jasmine.createSpyObj<BackupRequest>('BackupRequest', ['getStatus', 'runSnapshot']);
    request.getStatus.and.returnValue(of(makeStatus({
      media: { lastSuccessAt: '2026-12-12T11:40:00Z', source: 'application', bytes: 2048, ageHours: 0, late: false },
    })));
    TestBed.configureTestingModule({
      imports: [AdminBackups],
      providers: [
        ...commonTestProviders(),
        { provide: BackupRequest, useValue: request },
        { provide: PLATFORM_ID, useValue: 'browser' },
      ],
    });
    const fixture = TestBed.createComponent(AdminBackups);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;

    expect(el.querySelectorAll('table.adm-table').length).toBe(2);
    expect(el.textContent).toContain('prod/2026/12/20261212T030000Z-nuit-medias.tar.gz.age');
    expect(el.textContent).toContain('admin.backups.snapshotButton');
    expect(el.textContent).toContain('admin.backups.ageHours');
    expect(el.textContent).toContain('admin.backups.ageRecent');
    expect(/\p{Extended_Pictographic}/u.test(el.textContent ?? '')).toBeFalse();
  });
});
