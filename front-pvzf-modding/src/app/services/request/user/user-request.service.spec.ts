import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { UserRequestService } from './user-request.service';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('UserRequestService', () => {
  let service: UserRequestService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(UserRequestService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('getUser GET /user avec credentials', () => {
    let result: unknown;
    service.getUser().subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user'));
    expect(req.request.method).toBe('GET');
    expect(req.request.withCredentials).toBeTrue();
    req.flush({ email: 'a@b.com' });
    expect(result).toEqual({ email: 'a@b.com' });
  });

  it('getUserCardFragment GET /user/cardFragment', () => {
    let result: number | undefined;
    service.getUserCardFragment().subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/cardFragment'));
    expect(req.request.method).toBe('GET');
    req.flush(7);
    expect(result).toBe(7);
  });

  it('getUserPdp GET blob /user/pdp', () => {
    let result: Blob | undefined;
    service.getUserPdp().subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/pdp'));
    expect(req.request.method).toBe('GET');
    expect(req.request.responseType).toBe('blob');
    req.flush(new Blob(['img']));
    expect(result instanceof Blob).toBeTrue();
  });

  it('patchUserPdp PATCH multipart avec le fichier', () => {
    const file = new File(['x'], 'avatar.png', { type: 'image/png' });
    service.patchUserPdp(file).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/pdp'));
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body instanceof FormData).toBeTrue();
    expect((req.request.body as FormData).get('file')).toBe(file);
    req.flush(null);
  });

  it('getAllUsers GET /user renvoie la liste', () => {
    let result: unknown;
    service.getAllUsers().subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user'));
    expect(req.request.method).toBe('GET');
    req.flush([{ email: 'a@b.com' }]);
    expect(result).toEqual([{ email: 'a@b.com' }]);
  });

  it('getUserByEmail GET /user/:email', () => {
    service.getUserByEmail('a@b.com').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/a@b.com'));
    expect(req.request.method).toBe('GET');
    req.flush({ email: 'a@b.com' });
  });

  it('isVerified GET /user/isVerified', () => {
    let result: boolean | undefined;
    service.isVerified().subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/isVerified'));
    expect(req.request.method).toBe('GET');
    req.flush(true);
    expect(result).toBeTrue();
  });

  it('patchUserPassword / patchUserEmail / patchUserName : PATCH /user avec le bon corps', () => {
    service.patchUserPassword('pw', 'current').subscribe();
    const passwordReq = httpMock.expectOne((r) => r.method === 'PATCH' && r.url.endsWith('/api/user'));
    expect(passwordReq.request.body).toEqual({ password: 'pw', currentPassword: 'current' });
    passwordReq.flush({});

    service.patchUserEmail('new@b.com', 'current').subscribe();
    const emailReq = httpMock.expectOne((r) => r.method === 'PATCH' && r.url.endsWith('/api/user'));
    expect(emailReq.request.body).toEqual({ email: 'new@b.com', currentPassword: 'current' });
    emailReq.flush({});

    service.patchUserName('nick').subscribe();
    const nameReq = httpMock.expectOne((r) => r.method === 'PATCH' && r.url.endsWith('/api/user'));
    expect(nameReq.request.body).toEqual({ username: 'nick' });
    nameReq.flush({});
  });

  it('patchUserSlug PATCH /user/slug', () => {
    service.patchUserSlug('mon-slug').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/slug'));
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ slug: 'mon-slug' });
    req.flush({ message: 'ok', slug: 'mon-slug' });
  });

  it('patchUserVisibility PATCH /user/visibility', () => {
    service.patchUserVisibility(true).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/visibility'));
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ isPublic: true });
    req.flush({ message: 'ok', isPublic: true });
  });

  it('getPublicProfile encode le slug', () => {
    service.getPublicProfile('héros gelé').subscribe();

    const req = httpMock.expectOne((r) =>
      r.url.endsWith(`/api/user/public/${encodeURIComponent('héros gelé')}`),
    );
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('getPublicProfilePdp GET blob avec slug encodé', () => {
    service.getPublicProfilePdp('a b').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/public/a%20b/pdp'));
    expect(req.request.method).toBe('GET');
    expect(req.request.responseType).toBe('blob');
    req.flush(new Blob(['img']));
  });

  it('deleteUser DELETE /user', () => {
    service.deleteUser().subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user'));
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });
});
