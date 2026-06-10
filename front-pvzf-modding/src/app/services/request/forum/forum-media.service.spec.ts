import { TestBed } from '@angular/core/testing';
import { HttpEventType } from '@angular/common/http';
import { HttpTestingController } from '@angular/common/http/testing';

import { ForumMediaUploadService, UploadEvent, UploadedImage } from './forum-media.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('ForumMediaUploadService', () => {
  let service: ForumMediaUploadService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(ForumMediaUploadService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('uploadImage : POST multipart avec file (+ alt trim)', () => {
    service.uploadImage(new File(['x'], 'i.png'), '  legende  ').subscribe();
    const req = http.expectOne(`${BASE}/forum/media`);
    expect(req.request.method).toBe('POST');
    const body = req.request.body as FormData;
    expect(body.get('alt')).toBe('legende');
    expect(body.get('file')).toBeTruthy();
    req.flush({ url: 'u' });
  });

  it('uploadImage : alt vide non ajoute', () => {
    service.uploadImage(new File(['x'], 'i.png'), '   ').subscribe();
    const req = http.expectOne(`${BASE}/forum/media`);
    expect((req.request.body as FormData).has('alt')).toBeFalse();
    req.flush({ url: 'u' });
  });

  it('uploadImageWithProgress : progress puis done, withCredentials', () => {
    const events: UploadEvent[] = [];
    service
      .uploadImageWithProgress(new File(['x'], 'i.png'))
      .subscribe((e) => events.push(e));

    const req = http.expectOne(`${BASE}/forum/media`);
    expect(req.request.withCredentials).toBeTrue();

    req.event({ type: HttpEventType.Sent });
    req.event({ type: HttpEventType.UploadProgress, loaded: 25, total: 100 });
    const result: UploadedImage = { url: 'final' };
    req.flush(result);

    expect(events).toEqual([
      { kind: 'progress', progress: 25 },
      { kind: 'done', result },
    ]);
  });

  it('uploadImageWithProgress : progress 0 sans total', () => {
    const events: UploadEvent[] = [];
    service
      .uploadImageWithProgress(new File(['x'], 'i.png'))
      .subscribe((e) => events.push(e));

    const req = http.expectOne(`${BASE}/forum/media`);
    req.event({ type: HttpEventType.UploadProgress, loaded: 10 });
    req.flush({ url: 'u' });

    expect(events[0]).toEqual({ kind: 'progress', progress: 0 });
  });
});
