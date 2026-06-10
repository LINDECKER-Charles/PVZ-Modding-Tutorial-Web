import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';

import { ModuleEditorComponent } from './module-editor';
import { ModuleService } from '../../../services/request/tutorial/module.service';
import { ModuleTransferService } from '../../../services/request/tutorial/module-transfer.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import { commonTestProviders } from '../../../../testing/test-setup';
import { ModuleDetail, ServiceResult, ServiceResultData } from '../../../models/tutorial/tutorial.model';

function makeModule(over: Partial<ModuleDetail> = {}): ModuleDetail {
  return {
    id: 3, slug: 'm', title: 'Module', summary: 'sum', order: 0, language: 'fr',
    status: 'draft', author: { id: 1, username: 'a', slug: 'a', role: 'MODDEUR' } as unknown as ModuleDetail['author'],
    createdAt: '2026-01-01T00:00:00Z', lessons: [],
    ...over,
  };
}

describe('ModuleEditorComponent (logic)', () => {
  let moduleService: jasmine.SpyObj<ModuleService>;
  let transfer: jasmine.SpyObj<ModuleTransferService>;
  let toaster: jasmine.SpyObj<ToastService>;
  let router: jasmine.SpyObj<Router>;
  let auth: { moddeur: ReturnType<typeof signal<boolean>>; admin: ReturnType<typeof signal<boolean>>; };

    function build(slug: string | null = null): ModuleEditorComponent {
    moduleService = jasmine.createSpyObj<ModuleService>('ModuleService', [
      'getBySlug', 'create', 'update', 'delete',
    ]);
    moduleService.getBySlug.and.returnValue(of(makeModule()));
    moduleService.create.and.returnValue(of({ data: 'new-slug', message: 'ok' } as ServiceResultData<string>));
    moduleService.update.and.returnValue(of({} as ServiceResult));
    moduleService.delete.and.returnValue(of({} as ServiceResult));

    transfer = jasmine.createSpyObj<ModuleTransferService>('ModuleTransferService', ['exportModule']);
    transfer.exportModule.and.returnValue(of(void 0));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);
    router = jasmine.createSpyObj<Router>('Router', ['navigate']);
    router.navigate.and.resolveTo(true);
    auth = { moddeur: signal(true), admin: signal(false) };

    TestBed.configureTestingModule({
      imports: [ModuleEditorComponent],
      providers: [
        ...commonTestProviders(),
        { provide: ModuleService, useValue: moduleService },
        { provide: ModuleTransferService, useValue: transfer },
        { provide: ToastService, useValue: toaster },
        { provide: LanguageService, useValue: { current: () => 'en' } },
        {
          provide: AuthService,
          useValue: { isModdeurSignal: auth.moddeur, isAdminSignal: auth.admin },
        },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap(slug ? { slug } : {}) } } },
      ],
    });

    return TestBed.createComponent(ModuleEditorComponent).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== init =====

  it('mode création : pas de chargement', async () => {
    const c = build();
    await c.ngOnInit();
    expect(c['isEdit']()).toBeFalse();
    expect(moduleService.getBySlug).not.toHaveBeenCalled();
  });

  it('mode édition : remplit le formulaire, langue éditable', async () => {
    const c = build('m');
    await c.ngOnInit();
    expect(c['isEdit']()).toBeTrue();
    expect(c.titleCtrl.value).toBe('Module');
    // 1 module = 1 langue : la langue reste éditable en édition.
    expect(c['form'].get('language')?.disabled).toBeFalse();
    expect(c['form'].get('language')?.value).toBe('fr');
  });

  it('édition : module introuvable redirige', async () => {
    const c = build('ghost');
    moduleService.getBySlug.and.returnValue(throwError(() => ({ error: { message: '404' } })));
    await c.ngOnInit();
    expect(toaster.error).toHaveBeenCalledWith('404');
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
  });

  // ===== computed =====

  it('isPublished (création) suit l intention publish', () => {
    const c = build();
    expect(c['isPublished']()).toBeFalse();
    c['form'].get('publish')!.setValue(true);
    expect(c['isPublished']()).toBeTrue();
  });

  // ===== submit création / édition =====

  it('submit (création) crée puis navigue vers le détail du module via le slug renvoyé', async () => {
    const c = build();
    c.titleCtrl.setValue('Valid title');
    c['form'].get('publish')!.setValue(true);
    await c['submit']();
    const req = moduleService.create.calls.mostRecent().args[0];
    expect(req.title).toBe('Valid title');
    expect(req.publish).toBeTrue();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial', 'module', 'new-slug']);
  });

  it('submit (création) sans slug renvoyé reste sur l éditeur et signale l erreur', async () => {
    const c = build();
    c.titleCtrl.setValue('Valid title');
    moduleService.create.and.returnValue(of({ data: null, message: 'boom' } as ServiceResultData<string>));
    await c['submit']();
    expect(toaster.error).toHaveBeenCalledWith('boom');
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('submit (édition) met à jour, langue incluse dans le payload', async () => {
    const c = build('m');
    await c.ngOnInit();
    c.titleCtrl.setValue('Edited');
    c.statusCtrl.setValue('published');
    c['form'].get('language')!.setValue('en');
    await c['submit']();
    const [id, req] = moduleService.update.calls.mostRecent().args;
    expect(id).toBe(3);
    expect(req.title).toBe('Edited');
    expect(req.status).toBe('published');
    expect(req.language).toBe('en');
  });

  it('submit invalide marque les champs sans appeler le service', async () => {
    const c = build();
    c.titleCtrl.setValue('ab');
    await c['submit']();
    expect(moduleService.create).not.toHaveBeenCalled();
    expect(c.titleCtrl.touched).toBeTrue();
  });

  it('submit remonte l erreur', async () => {
    const c = build();
    c.titleCtrl.setValue('Valid title');
    moduleService.create.and.returnValue(throwError(() => ({ error: { message: 'srv' } })));
    await c['submit']();
    expect(toaster.error).toHaveBeenCalledWith('srv');
  });

  // ===== remove =====

  it('remove réservé aux admins', async () => {
    const c = build('m');
    await c.ngOnInit();
    await c['remove']();
    expect(moduleService.delete).not.toHaveBeenCalled();
    auth.admin.set(true);
    await c['remove']();
    expect(moduleService.delete).toHaveBeenCalledWith(3);
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
  });

  // ===== export =====

  it('exportModule télécharge l archive (MODDER+)', async () => {
    const c = build('m');
    await c.ngOnInit();
    await c['exportModule']();
    expect(transfer.exportModule).toHaveBeenCalledWith(3);
  });

  it('exportModule no-op si non modder', async () => {
    const c = build('m');
    await c.ngOnInit();
    auth.moddeur.set(false);
    await c['exportModule']();
    expect(transfer.exportModule).not.toHaveBeenCalled();
  });

  it('exportModule remonte l erreur', async () => {
    const c = build('m');
    await c.ngOnInit();
    transfer.exportModule.and.returnValue(throwError(() => ({ error: { message: 'exp-fail' } })));
    await c['exportModule']();
    expect(toaster.error).toHaveBeenCalledWith('exp-fail');
  });
});
