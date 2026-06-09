import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { SearchService } from './search.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('SearchService', () => {
  let service: SearchService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(SearchService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('scope par défaut "all", q vide -> non envoyé', () => {
    service.search('   ').subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/search`);
    expect(req.request.urlWithParams).toContain('scope=all');
    expect(req.request.urlWithParams).not.toContain('q=');
    expect(req.request.urlWithParams).not.toContain('language=');
    expect(req.request.urlWithParams).not.toContain('limit=');
    req.flush({});
  });

  it('propage q trimé, scope, language et limit', () => {
    service.search('  hello  ', 'forum', 'fr', 25).subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/search`);
    expect(req.request.urlWithParams).toContain('q=hello');
    expect(req.request.urlWithParams).toContain('scope=forum');
    expect(req.request.urlWithParams).toContain('language=fr');
    expect(req.request.urlWithParams).toContain('limit=25');
    req.flush({});
  });

  it('limit <= 0 ignoré', () => {
    service.search('x', 'all', undefined, 0).subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/search`);
    expect(req.request.urlWithParams).not.toContain('limit=');
    req.flush({});
  });
});
