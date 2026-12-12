import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { AdminMcpRequest } from './admin-mcp-request';
import { commonTestProviders } from '../../../../testing/test-setup';

const ORIGIN = 'http://localhost:5050';
const BASE = `${ORIGIN}/api`;

describe('AdminMcpRequest', () => {
  let service: AdminMcpRequest;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(AdminMcpRequest);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it("endpointUrl : origine de l'API + chemin MCP", () => {
    expect(service.endpointUrl('/api/mcp')).toBe(`${ORIGIN}/api/mcp`);
  });

  it('getConfig : GET config', () => {
    service.getConfig().subscribe();
    const req = http.expectOne(`${BASE}/admin/mcp/config`);
    expect(req.request.method).toBe('GET');
    expect(req.request.withCredentials).toBeTrue();
    req.flush({});
  });

  it('getTokens : sans `all` par défaut, `all=true` sur demande', () => {
    service.getTokens().subscribe();
    http.expectOne(`${BASE}/admin/mcp/tokens`).flush([]);

    service.getTokens(true).subscribe();
    http.expectOne(`${BASE}/admin/mcp/tokens?all=true`).flush([]);
  });

  it('createToken : POST du corps tel quel', () => {
    const body = { name: 'n', scopes: ['tutorial:read'], expiresInDays: 30, readOnly: true, allowedIps: [] };
    service.createToken(body).subscribe();
    const req = http.expectOne(`${BASE}/admin/mcp/tokens`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(body);
    req.flush({});
  });

  it('revokeToken : DELETE par id', () => {
    service.revokeToken(7).subscribe();
    const req = http.expectOne(`${BASE}/admin/mcp/tokens/7`);
    expect(req.request.method).toBe('DELETE');
    req.flush({ message: 'ok' });
  });

  it('getUsage : pagination en query string', () => {
    service.getUsage(7, 20, 40).subscribe();
    http.expectOne(`${BASE}/admin/mcp/tokens/7/usage?limit=20&offset=40`).flush({ entries: [], hasMore: false });
  });
});
