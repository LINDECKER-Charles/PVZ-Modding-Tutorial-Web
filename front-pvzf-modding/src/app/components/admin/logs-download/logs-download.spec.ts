import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { AdminLogsDownload } from './logs-download';
import { AdminRequest } from '../../../services/request/admin/admin-request';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('AdminLogsDownload', () => {
  let fixture: ComponentFixture<AdminLogsDownload>;
  let component: AdminLogsDownload;
  let admin: jasmine.SpyObj<AdminRequest>;

  beforeEach(async () => {
    admin = jasmine.createSpyObj<AdminRequest>('AdminRequest', ['downloadLogs']);

    await TestBed.configureTestingModule({
      imports: [AdminLogsDownload, TranslateModule.forRoot()],
      providers: [...commonTestProviders(), { provide: AdminRequest, useValue: admin }],
    }).compileComponents();

    fixture = TestBed.createComponent(AdminLogsDownload);
    component = fixture.componentInstance;
    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
    fixture.detectChanges();
  });

  it('plage invalide (from > to) -> erreur sans appel', () => {
    component.fromFilter = '2025-12-31';
    component.toFilter = '2025-01-01';
    component.download();
    expect(component.error()).toBe('admin.logsDownload.invalidRange');
    expect(admin.downloadLogs).not.toHaveBeenCalled();
  });

  it('download : succès passe les bornes (undefined si vide)', () => {
    admin.downloadLogs.and.returnValue(of(undefined));
    component.download();
    expect(admin.downloadLogs).toHaveBeenCalledWith(undefined, undefined);
    expect(component.downloading()).toBeFalse();
    expect(component.error()).toBeNull();
  });

  it('download : erreur serveur -> message', () => {
    admin.downloadLogs.and.returnValue(throwError(() => ({ error: { message: 'KO' } })));
    component.fromFilter = '2025-01-01';
    component.download();
    expect(admin.downloadLogs).toHaveBeenCalledWith('2025-01-01', undefined);
    expect(component.error()).toBe('KO');
    expect(component.downloading()).toBeFalse();
  });

  it('download : no-op si déjà en cours', () => {
    component.downloading.set(true);
    component.download();
    expect(admin.downloadLogs).not.toHaveBeenCalled();
  });

  it('reset vide les filtres et l\'erreur', () => {
    component.fromFilter = 'x';
    component.toFilter = 'y';
    component.error.set('e');
    component.reset();
    expect(component.fromFilter).toBe('');
    expect(component.toFilter).toBe('');
    expect(component.error()).toBeNull();
  });
});
