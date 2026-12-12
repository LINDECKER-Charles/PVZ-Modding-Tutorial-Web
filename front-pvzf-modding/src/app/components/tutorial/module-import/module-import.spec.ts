import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { ModuleImportComponent } from './module-import';
import { ModuleTransferService } from '../../../services/request/tutorial/module-transfer.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { ImportPreview, ImportReport } from '../../../models/tutorial/tutorial.model';

const previewOk: ImportPreview = {
  schemaVersion: '1',
  compatible: true,
  modules: [{ slug: 'm', title: 'M', language: 'fr', lessonCount: 2 }],
  mediaCount: 3,
};

const report: ImportReport = {
  schemaVersion: '1',
  modules: [{ slug: 'm', action: 'created', lessons: 2, blocks: 5 }],
  mediaImported: 3,
  warnings: [],
};

describe('ModuleImportComponent', () => {
  let fixture: ComponentFixture<ModuleImportComponent>;
  let c: ModuleImportComponent;
  let transfer: jasmine.SpyObj<ModuleTransferService>;
  let toaster: jasmine.SpyObj<ToastService>;

  const file = () => new File(['x'], 'mod.zip', { type: 'application/zip' });
  const fileEvent = (f: File | null) =>
    ({ target: { files: f ? [f] : [] } } as unknown as Event);

  beforeEach(async () => {
    transfer = jasmine.createSpyObj<ModuleTransferService>('ModuleTransferService', [
      'importPreview',
      'importModule',
    ]);
    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);

    await TestBed.configureTestingModule({
      imports: [ModuleImportComponent, TranslateModule.forRoot()],
      providers: [
        provideHttpClient(withXhr()),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ModuleTransferService, useValue: transfer },
        { provide: ToastService, useValue: toaster },
        { provide: AuthService, useValue: { isModdeurSignal: signal(true) } as unknown as AuthService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ModuleImportComponent);
    c = fixture.componentInstance;
    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
    fixture.detectChanges();
  });

  it('isModdeur reflète l\'auth', () => {
    expect(c['isModdeur']()).toBeTrue();
  });

  it('nativeName : repli sur le code inconnu', () => {
    expect(c['nativeName']('fr')).toBe('Français');
    expect(c['nativeName']('zz')).toBe('zz');
  });

  it('sélection fichier déclenche la prévisualisation', () => {
    transfer.importPreview.and.returnValue(of(previewOk));
    c['onFileInput'](fileEvent(file()));
    expect(transfer.importPreview).toHaveBeenCalled();
    expect(c['preview']()).toEqual(previewOk);
    expect(c['canImport']()).toBeTrue();
  });

  it('onFileInput sans fichier : no-op', () => {
    c['onFileInput'](fileEvent(null));
    expect(transfer.importPreview).not.toHaveBeenCalled();
  });

  it('preview en erreur -> message mappé', () => {
    transfer.importPreview.and.returnValue(throwError(() => ({ error: { message: 'bad zip' } })));
    c['onFileInput'](fileEvent(file()));
    expect(c['previewState'].error()).toBe('bad zip');
    expect(c['preview']()).toBeNull();
  });

  it('canImport false si aperçu incompatible', () => {
    transfer.importPreview.and.returnValue(of({ ...previewOk, compatible: false }));
    c['onFileInput'](fileEvent(file()));
    expect(c['canImport']()).toBeFalse();
  });

  it('confirmImport : succès pose le rapport + toast', () => {
    transfer.importPreview.and.returnValue(of(previewOk));
    transfer.importModule.and.returnValue(of(report));
    c['onFileInput'](fileEvent(file()));
    c['confirmImport']();
    expect(transfer.importModule).toHaveBeenCalledWith(jasmine.any(File), 'upsert');
    expect(c['report']()).toEqual(report);
    expect(toaster.success).toHaveBeenCalledWith('tutorial.transfer.importSuccess');
  });

  it('confirmImport : no-op sans aperçu compatible', () => {
    c['confirmImport']();
    expect(transfer.importModule).not.toHaveBeenCalled();
  });

  it('confirmImport : erreur -> message mappé', () => {
    transfer.importPreview.and.returnValue(of(previewOk));
    transfer.importModule.and.returnValue(throwError(() => ({})));
    c['onFileInput'](fileEvent(file()));
    c['confirmImport']();
    expect(c['importState'].error()).toBe('tutorial.transfer.errorGeneric');
  });

  it('onDrop sélectionne le fichier déposé', () => {
    transfer.importPreview.and.returnValue(of(previewOk));
    const evt = {
      preventDefault: jasmine.createSpy(),
      dataTransfer: { files: [file()] },
    } as unknown as DragEvent;
    c['onDrop'](evt);
    expect(c['dragging']()).toBeFalse();
    expect(transfer.importPreview).toHaveBeenCalled();
  });

  it('onDragOver / onDragLeave togglent dragging', () => {
    const evt = { preventDefault: () => {} } as unknown as DragEvent;
    c['onDragOver'](evt);
    expect(c['dragging']()).toBeTrue();
    c['onDragLeave'](evt);
    expect(c['dragging']()).toBeFalse();
  });

  it('reset vide tout', () => {
    transfer.importPreview.and.returnValue(of(previewOk));
    c['onFileInput'](fileEvent(file()));
    c['reset']();
    expect(c['file']()).toBeNull();
    expect(c['preview']()).toBeNull();
    expect(c['report']()).toBeNull();
  });
});
