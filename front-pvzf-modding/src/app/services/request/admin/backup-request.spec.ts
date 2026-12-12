import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { BackupRequest } from './backup-request';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('BackupRequest', () => {
  let service: BackupRequest;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(BackupRequest);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getStatus : GET /admin/backups', () => {
    service.getStatus().subscribe();
    const req = http.expectOne(`${BASE}/admin/backups`);
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('runSnapshot : POST /admin/backups/run', () => {
    service.runSnapshot().subscribe();
    const req = http.expectOne(`${BASE}/admin/backups/run`);
    expect(req.request.method).toBe('POST');
    req.flush({ running: true, trigger: 'manual', startedAt: '2026-12-12T20:00:00Z', lastRun: null });
  });
});
