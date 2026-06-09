import { TestBed } from '@angular/core/testing';
import { HttpHeaders } from '@angular/common/http';
import { HttpTestingController } from '@angular/common/http/testing';

import { ModuleTransferService } from './module-transfer.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('ModuleTransferService', () => {
  let service: ModuleTransferService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(ModuleTransferService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('exportModule : GET blob, withCredentials, param withTranslations', () => {
    const clickSpy = spyOn(HTMLAnchorElement.prototype, 'click');
    spyOn(URL, 'createObjectURL').and.returnValue('blob:fake');
    spyOn(URL, 'revokeObjectURL');

    service.exportModule(7, true).subscribe();

    const req = http.expectOne(`${BASE}/tutorial/modules/7/export?withTranslations=true`);
    expect(req.request.method).toBe('GET');
    expect(req.request.responseType).toBe('blob');
    expect(req.request.withCredentials).toBeTrue();

    req.flush(new Blob(['zip']), {
      headers: new HttpHeaders({ 'Content-Disposition': 'attachment; filename="cours.zip"' }),
    });

    expect(clickSpy).toHaveBeenCalled();
    expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:fake');
  });

  it('exportModule : withTranslations=false', () => {
    spyOn(HTMLAnchorElement.prototype, 'click');
    spyOn(URL, 'createObjectURL').and.returnValue('blob:fake');
    spyOn(URL, 'revokeObjectURL');

    service.exportModule(7, false).subscribe();
    const req = http.expectOne(`${BASE}/tutorial/modules/7/export?withTranslations=false`);
    req.flush(new Blob(['zip']));
  });

  it('exportModule : body null -> aucun telechargement declenche', () => {
    const clickSpy = spyOn(HTMLAnchorElement.prototype, 'click');
    service.exportModule(7, false).subscribe();
    const req = http.expectOne((r) => r.url.includes('/export'));
    req.flush(null);
    expect(clickSpy).not.toHaveBeenCalled();
  });

  it('importPreview : POST multipart', () => {
    const file = new File(['x'], 'a.zip');
    service.importPreview(file).subscribe();
    const req = http.expectOne(`${BASE}/tutorial/modules/import/preview`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body instanceof FormData).toBeTrue();
    expect(req.request.withCredentials).toBeTrue();
    req.flush({});
  });

  it('importModule : POST multipart avec mode', () => {
    const file = new File(['x'], 'a.zip');
    service.importModule(file, 'merge' as never).subscribe();
    const req = http.expectOne(`${BASE}/tutorial/modules/import`);
    const body = req.request.body as FormData;
    expect(body instanceof FormData).toBeTrue();
    expect(body.get('mode')).toBe('merge');
    req.flush({});
  });
});
