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
import { ContentTranslation, ModuleDetail, ModuleTranslationCandidate, ServiceResult, ServiceResultData } from '../../../models/tutorial/tutorial.model';

function makeModule(over: Partial<ModuleDetail> = {}): ModuleDetail {
  return {
    id: 3, slug: 'm', title: 'Module', summary: 'sum', order: 0, language: 'fr',
    status: 'draft', author: { id: 1, username: 'a', slug: 'a', role: 'MODDEUR' } as unknown as ModuleDetail['author'],
    createdAt: '2026-01-01T00:00:00Z', lessons: [],
    translations: [{ language: 'en', slug: 'm-en', title: 'Module' } as unknown as NonNullable<ModuleDetail['translations']>[number]],
    languages: ['fr'],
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
      'getBySlug', 'create', 'update', 'delete', 'translateModule',
      'listTranslations', 'searchModulesForTranslation',
    ]);
    moduleService.getBySlug.and.returnValue(of(makeModule()));
    moduleService.create.and.returnValue(of({ data: 'new-slug', message: 'ok' } as ServiceResultData<string>));
    moduleService.update.and.returnValue(of({} as ServiceResult));
    moduleService.delete.and.returnValue(of({} as ServiceResult));
    moduleService.translateModule.and.returnValue(of({ data: 'fr-copy', message: 'ok' } as ServiceResultData<string>));
    moduleService.listTranslations.and.returnValue(of([] as ContentTranslation[]));
    moduleService.searchModulesForTranslation.and.returnValue(
      of([{ id: 9, slug: 'cand', title: 'Cand', language: 'fr' }] as ModuleTranslationCandidate[]),
    );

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

  it('mode édition : remplit le formulaire et fige la langue', async () => {
    const c = build('m');
    await c.ngOnInit();
    expect(c['isEdit']()).toBeTrue();
    expect(c.titleCtrl.value).toBe('Module');
    expect(c['form'].get('language')?.disabled).toBeTrue();
    expect(c['translations']().length).toBe(1);
    expect(c['moduleLanguageSig']()).toBe('fr');
  });

  it('édition : module introuvable redirige', async () => {
    const c = build('ghost');
    moduleService.getBySlug.and.returnValue(throwError(() => ({ error: { message: '404' } })));
    await c.ngOnInit();
    expect(toaster.error).toHaveBeenCalledWith('404');
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
  });

  // ===== computed =====

  it('currentLanguageName reflète la langue du module édité', async () => {
    const c = build('m');
    await c.ngOnInit(); // fr
    expect(c['currentLanguageName']()).toBeTruthy();
  });

  it('targetLanguage suit le champ langue (création)', () => {
    const c = build();
    expect(c['targetLanguage']()).toBe('fr');
    c['form'].get('language')!.setValue('en');
    expect(c['targetLanguage']()).toBe('en');
  });

  it('isPublished (création) suit l intention publish', () => {
    const c = build();
    expect(c['isPublished']()).toBeFalse();
    c['form'].get('publish')!.setValue(true);
    expect(c['isPublished']()).toBeTrue();
  });

  it('nativeName retombe sur le code', () => {
    const c = build();
    expect(c['nativeName']('zz')).toBe('zz');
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

  it('submit (édition) met à jour', async () => {
    const c = build('m');
    await c.ngOnInit();
    c.titleCtrl.setValue('Edited');
    c.statusCtrl.setValue('published');
    await c['submit']();
    const [id, req] = moduleService.update.calls.mostRecent().args;
    expect(id).toBe(3);
    expect(req.title).toBe('Edited');
    expect(req.status).toBe('published');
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

  // ===== Feature 37 : création comme traduction par copie liée =====

  it('cocher « traduction » ouvre le sélecteur de source', () => {
    const c = build();
    c['onIsTranslationChange'](true);
    expect(c['isTranslation']()).toBeTrue();
    expect(c['sourceModalOpen']()).toBeTrue();
  });

  it('décocher referme le modal et oublie la source', () => {
    const c = build();
    c['onIsTranslationChange'](true);
    c['onSourceSelected']({ id: 9, slug: 'cand', title: 'Cand', language: 'fr' });
    c['onIsTranslationChange'](false);
    expect(c['isTranslation']()).toBeFalse();
    expect(c['sourceModalOpen']()).toBeFalse();
    expect(c['translationSource']()).toBeNull();
  });

  it('sélectionner un candidat le mémorise et ferme le modal', () => {
    const c = build();
    c['onIsTranslationChange'](true);
    c['onSourceSelected']({ id: 9, slug: 'cand', title: 'Cand', language: 'fr' });
    expect(c['translationSource']()?.id).toBe(9);
    expect(c['sourceModalOpen']()).toBeFalse();
  });

  it('annuler le modal sans source choisie décoche la case', () => {
    const c = build();
    c['onIsTranslationChange'](true);
    c['onSourceCancel']();
    expect(c['sourceModalOpen']()).toBeFalse();
    expect(c['isTranslation']()).toBeFalse();
  });

  it('submit (traduction) appelle translateModule(id, langue) puis redirige vers l édition du nouveau slug', async () => {
    const c = build();
    c['form'].get('language')!.setValue('en');
    c['onIsTranslationChange'](true);
    c['onSourceSelected']({ id: 9, slug: 'cand', title: 'Cand', language: 'fr' });
    await c['submit']();
    expect(moduleService.translateModule).toHaveBeenCalledWith(9, 'en');
    expect(moduleService.create).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial', 'module', 'fr-copy', 'edit']);
  });

  it('submit (traduction) sans source choisie ré-ouvre le modal et signale l erreur', async () => {
    const c = build();
    c['isTranslation'].set(true);
    await c['submit']();
    expect(moduleService.translateModule).not.toHaveBeenCalled();
    expect(c['sourceModalOpen']()).toBeTrue();
    expect(toaster.error).toHaveBeenCalled();
  });

  it('submit (traduction) mappe « langue déjà présente » (409) sur la clé errorAlreadyTranslated', async () => {
    const c = build();
    c['onIsTranslationChange'](true);
    c['onSourceSelected']({ id: 9, slug: 'cand', title: 'Cand', language: 'fr' });
    moduleService.translateModule.and.returnValue(throwError(() => ({ status: 409, error: {} })));
    await c['submit']();
    expect(toaster.error).toHaveBeenCalledWith('tutorial.translations.errorAlreadyTranslated');
  });

  it('submit (traduction) mappe le code translation_same_language', async () => {
    const c = build();
    c['onIsTranslationChange'](true);
    c['onSourceSelected']({ id: 9, slug: 'cand', title: 'Cand', language: 'fr' });
    moduleService.translateModule.and.returnValue(
      throwError(() => ({ status: 400, error: { code: 'translation_same_language' } })),
    );
    await c['submit']();
    expect(toaster.error).toHaveBeenCalledWith('tutorial.translations.errorSameLanguage');
  });

  // ===== export =====

  it('exportModule télécharge l archive (MODDER+)', async () => {
    const c = build('m');
    await c.ngOnInit();
    c['exportWithTranslations'].set(true);
    await c['exportModule']();
    expect(transfer.exportModule).toHaveBeenCalledWith(3, true);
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
