import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { ProgressService } from './progress.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { LessonProgress } from '../../../models/tutorial/progress.model';

const BASE = 'http://localhost:5050/api';

describe('ProgressService', () => {
  let service: ProgressService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(ProgressService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getProgress : GET et hydrate le cache (stateOf / isDone)', () => {
    const rows: LessonProgress[] = [
      { lessonId: 1, state: 'done' },
      { lessonId: 2, state: 'seen' },
    ];
    service.getProgress('blocks').subscribe();

    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/tutorial/progress`);
    expect(req.request.method).toBe('GET');
    expect(req.request.urlWithParams).toContain('moduleSlug=blocks');
    req.flush(rows);

    expect(service.stateOf(1)).toBe('done');
    expect(service.isDone(1)).toBeTrue();
    expect(service.stateOf(2)).toBe('seen');
    expect(service.isDone(2)).toBeFalse();
    expect(service.progress().size).toBe(2);
  });

  it('getProgress sans slug : pas de param moduleSlug', () => {
    service.getProgress().subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/tutorial/progress`);
    expect(req.request.urlWithParams).not.toContain('moduleSlug=');
    req.flush([]);
  });

  it('getProgress en erreur sans slug : reset cache + emet tableau vide', () => {
    service.getProgress('m').subscribe(); // pre-remplit
    http.expectOne((r) => r.url.split('?')[0] === `${BASE}/tutorial/progress`).flush([{ lessonId: 9, state: 'done' }]);
    expect(service.stateOf(9)).toBe('done');

    let emitted: LessonProgress[] | undefined;
    service.getProgress().subscribe((v) => (emitted = v));
    http.expectOne((r) => r.url.split('?')[0] === `${BASE}/tutorial/progress`).error(new ProgressEvent('err'), { status: 401 });

    expect(emitted).toEqual([]);
    expect(service.progress().size).toBe(0);
  });

  it('getProgress en erreur AVEC slug : ne vide pas le cache global', () => {
    service.getProgress().subscribe();
    http.expectOne((r) => r.url.split('?')[0] === `${BASE}/tutorial/progress`).flush([{ lessonId: 5, state: 'done' }]);

    service.getProgress('m').subscribe();
    http.expectOne((r) => r.url.split('?')[0] === `${BASE}/tutorial/progress`).error(new ProgressEvent('err'), { status: 401 });

    expect(service.stateOf(5)).toBe('done');
  });

  it('setProgress : POST et patch optimiste au succes', () => {
    service.setProgress(3, 'done').subscribe();
    const req = http.expectOne(`${BASE}/tutorial/lessons/3/progress`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ state: 'done' });
    req.flush({ lessonId: 3, state: 'done' });

    expect(service.isDone(3)).toBeTrue();
  });

  it('reset vide le cache', () => {
    service.setProgress(3, 'done').subscribe();
    http.expectOne(`${BASE}/tutorial/lessons/3/progress`).flush({ lessonId: 3, state: 'done' });
    service.reset();
    expect(service.progress().size).toBe(0);
  });
});
