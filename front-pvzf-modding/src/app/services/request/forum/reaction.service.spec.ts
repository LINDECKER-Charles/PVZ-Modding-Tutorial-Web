import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { ReactionService } from './reaction.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('ReactionService', () => {
  let service: ReactionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(ReactionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('toggle : POST /reactions avec la requête', () => {
    const body = { targetType: 'topic', targetId: 5, type: 'like' } as never;
    service.toggle(body).subscribe();
    const req = http.expectOne(`${BASE}/reactions`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(body);
    req.flush({ success: true });
  });
});
