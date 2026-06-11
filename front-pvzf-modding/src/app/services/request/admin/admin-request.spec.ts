import { TestBed } from '@angular/core/testing';
import { HttpTestingController, TestRequest } from '@angular/common/http/testing';

import { AdminRequest } from './admin-request';
import { commonTestProviders } from '../../../../testing/test-setup';
import { Roles } from '../../../models/user/roles';

const BASE = 'http://localhost:5050/api';

describe('AdminRequest', () => {
  let service: AdminRequest;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(AdminRequest);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /**
   * Les helpers CRUD embarquent la query string DANS l'URL (cf. buildUrl), donc
   * `req.request.params` est vide : on matche sur le path et on lit les params
   * via URLSearchParams.
   */
  function expectByPath(path: string): { req: TestRequest; qs: URLSearchParams } {
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}${path}`);
    const qs = new URLSearchParams(req.request.url.split('?')[1] ?? '');
    return { req, qs };
  }

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  describe('getUsers', () => {
    it('défaut : limit/offset, ignore les filtres vides', () => {
      service.getUsers().subscribe();
      const { req, qs } = expectByPath('/admin');
      expect(qs.get('limit')).toBe('20');
      expect(qs.get('offset')).toBe('0');
      expect(qs.has('search')).toBeFalse();
      expect(qs.has('role')).toBeFalse();
      req.flush({ items: [], total: 0 });
    });

    it('applique search/role/verified', () => {
      service.getUsers(10, 5, { search: '  bob ', role: Roles.User, verified: true }).subscribe();
      const { req, qs } = expectByPath('/admin');
      expect(qs.get('search')).toBe('bob');
      expect(qs.get('role')).toBe(Roles.User);
      expect(qs.get('verified')).toBe('true');
      req.flush({ items: [], total: 0 });
    });

    it('search blanc => undefined (absent)', () => {
      service.getUsers(20, 0, { search: '   ' }).subscribe();
      const { req, qs } = expectByPath('/admin');
      expect(qs.has('search')).toBeFalse();
      req.flush({ items: [], total: 0 });
    });
  });

  it('getUser encode l email', () => {
    service.getUser('a+b@x.com').subscribe();
    const req = http.expectOne(`${BASE}/admin/${encodeURIComponent('a+b@x.com')}`);
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('updateUserRole PATCH avec body role', () => {
    service.updateUserRole('u@x.com', Roles.Moddeur).subscribe();
    const req = http.expectOne(`${BASE}/admin/${encodeURIComponent('u@x.com')}/role`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ role: Roles.Moddeur });
    req.flush({ message: 'ok', role: Roles.Moddeur });
  });

  describe('banUser', () => {
    it('ban => rôle Banned', () => {
      service.banUser('u@x.com').subscribe();
      const req = http.expectOne(`${BASE}/admin/${encodeURIComponent('u@x.com')}/role`);
      expect(req.request.body).toEqual({ role: Roles.Banned });
      req.flush({ message: 'ok', role: Roles.Banned });
    });

    it('unban => rôle User', () => {
      service.banUser('u@x.com', false).subscribe();
      const req = http.expectOne(`${BASE}/admin/${encodeURIComponent('u@x.com')}/role`);
      expect(req.request.body).toEqual({ role: Roles.User });
      req.flush({ message: 'ok', role: Roles.User });
    });
  });

  it('deleteUser DELETE', () => {
    service.deleteUser('u@x.com').subscribe();
    const req = http.expectOne(`${BASE}/admin/${encodeURIComponent('u@x.com')}`);
    expect(req.request.method).toBe('DELETE');
    req.flush({});
  });

  it('getUserPdp en blob', () => {
    service.getUserPdp('u@x.com').subscribe();
    const req = http.expectOne(`${BASE}/admin/pdp/${encodeURIComponent('u@x.com')}`);
    expect(req.request.responseType).toBe('blob');
    req.flush(new Blob(['x']));
  });

  describe('getAuditLogs', () => {
    it('défaut : limit 50 / offset 0', () => {
      service.getAuditLogs().subscribe();
      const { req, qs } = expectByPath('/admin/audit-logs');
      expect(qs.get('limit')).toBe('50');
      expect(qs.get('offset')).toBe('0');
      req.flush({ items: [], total: 0 });
    });

    it('methods multi-valeurs via append', () => {
      service
        .getAuditLogs({ userId: 3, action: 'login', methods: ['GET', 'POST'], path: '/x', ip: '1.1.1.1', status: 200, from: 'a', to: 'b', limit: 10, offset: 2 })
        .subscribe();
      const { req, qs } = expectByPath('/admin/audit-logs');
      expect(qs.getAll('method')).toEqual(['GET', 'POST']);
      expect(qs.get('userId')).toBe('3');
      expect(qs.get('status')).toBe('200');
      expect(qs.get('limit')).toBe('10');
      req.flush({ items: [], total: 0 });
    });
  });

  it('getModerationQueue GET', () => {
    service.getModerationQueue().subscribe();
    http.expectOne(`${BASE}/admin/moderation`).flush({});
  });

  it('getUserContent paginé', () => {
    service.getUserContent(5, 2, 30).subscribe();
    const { req, qs } = expectByPath('/admin/users/5/content');
    expect(qs.get('page')).toBe('2');
    expect(qs.get('pageSize')).toBe('30');
    req.flush({});
  });

  it('deleteContent DELETE typé', () => {
    service.deleteContent('topic', 9).subscribe();
    const req = http.expectOne(`${BASE}/admin/content/topic/9`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('getUserMessages / getUserMedia / getUserConversations / getConversationMessages', () => {
    service.getUserMessages(1).subscribe();
    expectByPath('/admin/users/1/messages').req.flush({});
    service.getUserMedia(1).subscribe();
    expectByPath('/admin/users/1/media').req.flush({});
    service.getUserConversations(1).subscribe();
    expectByPath('/admin/users/1/conversations').req.flush({});
    service.getConversationMessages(1, 2).subscribe();
    expectByPath('/admin/users/1/conversations/2/messages').req.flush({});
  });

  it('getUserMediaFile : blob authentifié, chemin en query', () => {
    let result: Blob | undefined;
    service.getUserMediaFile(1, 'uploads/forum-media/a.png').subscribe((b) => (result = b));
    const { req, qs } = expectByPath('/admin/users/1/media/file');
    expect(qs.get('path')).toBe('uploads/forum-media/a.png');
    expect(req.request.responseType).toBe('blob');
    expect(req.request.withCredentials).toBeTrue();
    req.flush(new Blob());
    expect(result).toBeDefined();
  });

  it('getStorageStats / recalculateStorage', () => {
    service.getStorageStats().subscribe();
    http.expectOne(`${BASE}/admin/storage`).flush({});
    service.recalculateStorage().subscribe();
    const post = http.expectOne(`${BASE}/admin/storage/recalculate`);
    expect(post.request.method).toBe('POST');
    post.flush({});
  });

  describe('getStorageImages', () => {
    it('sans dossier => folder absent', () => {
      service.getStorageImages().subscribe();
      const { req, qs } = expectByPath('/admin/storage/images');
      expect(qs.has('folder')).toBeFalse();
      expect(qs.get('pageSize')).toBe('24');
      req.flush({});
    });

    it('avec dossier', () => {
      service.getStorageImages('forum', 2, 12).subscribe();
      const { req, qs } = expectByPath('/admin/storage/images');
      expect(qs.get('folder')).toBe('forum');
      req.flush({});
    });
  });

  describe('downloadLogs (browser)', () => {
    it('télécharge le blob et déclenche le download avec le nom du Content-Disposition', () => {
      const click = jasmine.createSpy('click');
      const anchor = { href: '', download: '', rel: '', click, remove: jasmine.createSpy('remove') } as unknown as HTMLAnchorElement;
      const doc = service['document'] as Document;
      spyOn(doc, 'createElement').and.returnValue(anchor);
      spyOn(doc.body, 'appendChild').and.callFake(<T extends Node>(n: T) => n);
      spyOn(URL, 'createObjectURL').and.returnValue('blob:1');
      spyOn(URL, 'revokeObjectURL');

      service.downloadLogs('2026-01-01', '2026-02-01').subscribe();
      const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/admin/logs/download`);
      const qs = new URLSearchParams(req.request.url.split('?')[1] ?? '');
      expect(qs.get('from')).toBe('2026-01-01');
      req.flush(new Blob(['zip']), {
        headers: { 'Content-Disposition': 'attachment; filename="logs.zip"' },
      });

      expect(anchor.download).toBe('logs.zip');
      expect(click).toHaveBeenCalled();
      expect(URL.revokeObjectURL).toHaveBeenCalled();
    });

    it('nom de repli si pas de Content-Disposition', () => {
      const anchor = { href: '', download: '', rel: '', click: () => {}, remove: () => {} } as unknown as HTMLAnchorElement;
      const doc = service['document'] as Document;
      spyOn(doc, 'createElement').and.returnValue(anchor);
      spyOn(doc.body, 'appendChild').and.callFake(<T extends Node>(n: T) => n);
      spyOn(URL, 'createObjectURL').and.returnValue('blob:1');
      spyOn(URL, 'revokeObjectURL');

      service.downloadLogs().subscribe();
      const req = http.expectOne(`${BASE}/admin/logs/download`);
      req.flush(new Blob(['zip']));
      expect(anchor.download).toMatch(/^logs-\d{4}-\d{2}-\d{2}\.zip$/);
    });

    it('corps vide => pas de download déclenché', () => {
      const doc = service['document'] as Document;
      const create = spyOn(doc, 'createElement');
      service.downloadLogs().subscribe();
      const req = http.expectOne(`${BASE}/admin/logs/download`);
      req.flush(null);
      expect(create).not.toHaveBeenCalled();
    });
  });
});
