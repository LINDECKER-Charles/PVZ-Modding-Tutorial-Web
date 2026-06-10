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
import { ModuleDetail } from '../../../models/tutorial/tutorial.model';

function makeModule(over: Partial<ModuleDetail> = {}): ModuleDetail {
  return {
    id: 3, slug: 'm', title: 'Module', summary: 'sum', order: 0, language: 'fr',
    status: 'draft', author: { id: 1, username: 'a', slug: 'a', role: 'MODDEUR' } as any,
    createdAt: '2026-01-01T00:00:00Z', lessons: [],
    translations: [{ language: 'en', slug: 'm-en', title: 'Module' } as any],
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

  const m = (c: ModuleEditorComponent) => c as any;

  function build(slug: string | null = null): ModuleEditorComponent {
    moduleService = jasmine.createSpyObj<ModuleService>('ModuleService', [
      'getBySlug', 'create', 'update', 'delete', 'createTranslation', 'linkTranslation',
      'listTranslations', 'searchModulesForTranslation',
    ]);
    moduleService.getBySlug.and.returnValue(of(makeModule()));
    moduleService.create.and.returnValue(of({ data: 'new-slug', message: 'ok' } as any));
    moduleService.update.and.returnValue(of({} as any));
    moduleService.delete.and.returnValue(of({} as any));
    moduleService.createTranslation.and.returnValue(of({ data: { slug: 'm-de' }, message: 'ok' } as any));
    moduleService.linkTranslation.and.returnValue(of({} as any));
    moduleService.listTranslations.and.returnValue(of([] as any));
    moduleService.searchModulesForTranslation.and.returnValue(of([{ slug: 'cand', title: 'Cand' }] as any));

    transfer = jasmine.createSpyObj<ModuleTransferService>('ModuleTransferService', ['exportModule']);
    transfer.exportModule.and.returnValue(of({} as any));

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
    expect(m(c).isEdit()).toBeFalse();
    expect(moduleService.getBySlug).not.toHaveBeenCalled();
  });

  it('mode édition : remplit le formulaire et fige la langue', async () => {
    const c = build('m');
    await c.ngOnInit();
    expect(m(c).isEdit()).toBeTrue();
    expect(c.titleCtrl.value).toBe('Module');
    expect(m(c).form.get('language')?.disabled).toBeTrue();
    expect(m(c).translations().length).toBe(1);
    expect(m(c).moduleLanguageSig()).toBe('fr');
  });

  it('édition : module introuvable redirige', async () => {
    const c = build('ghost');
    moduleService.getBySlug.and.returnValue(throwError(() => ({ error: { message: '404' } })));
    await c.ngOnInit();
    expect(toaster.error).toHaveBeenCalledWith('404');
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
  });

  // ===== computed =====

  it('currentLanguageName / availableTranslationLanguages exclut langue + traductions prises', async () => {
    const c = build('m');
    await c.ngOnInit(); // fr + traduction en
    expect(m(c).currentLanguageName()).toBeTruthy();
    const codes = m(c).availableTranslationLanguages().map((x: any) => x.code);
    expect(codes).not.toContain('fr');
    expect(codes).not.toContain('en');
  });

  it('isPublished (création) suit l intention publish', () => {
    const c = build();
    expect(m(c).isPublished()).toBeFalse();
    m(c).form.get('publish')!.setValue(true);
    expect(m(c).isPublished()).toBeTrue();
  });

  it('nativeName retombe sur le code', () => {
    const c = build();
    expect(m(c).nativeName('zz')).toBe('zz');
  });

  // ===== submit création / édition =====

  it('submit (création) crée puis navigue vers le détail du module via le slug renvoyé', async () => {
    const c = build();
    c.titleCtrl.setValue('Valid title');
    m(c).form.get('publish')!.setValue(true);
    await m(c).submit();
    const req = moduleService.create.calls.mostRecent().args[0];
    expect(req.title).toBe('Valid title');
    expect(req.publish).toBeTrue();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial', 'module', 'new-slug']);
  });

  it('submit (création) sans slug renvoyé reste sur l éditeur et signale l erreur', async () => {
    const c = build();
    c.titleCtrl.setValue('Valid title');
    moduleService.create.and.returnValue(of({ data: null, message: 'boom' } as any));
    await m(c).submit();
    expect(toaster.error).toHaveBeenCalledWith('boom');
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('submit (édition) met à jour', async () => {
    const c = build('m');
    await c.ngOnInit();
    c.titleCtrl.setValue('Edited');
    c.statusCtrl.setValue('published');
    await m(c).submit();
    const [id, req] = moduleService.update.calls.mostRecent().args;
    expect(id).toBe(3);
    expect(req.title).toBe('Edited');
    expect(req.status).toBe('published');
  });

  it('submit invalide marque les champs sans appeler le service', async () => {
    const c = build();
    c.titleCtrl.setValue('ab');
    await m(c).submit();
    expect(moduleService.create).not.toHaveBeenCalled();
    expect(c.titleCtrl.touched).toBeTrue();
  });

  it('submit remonte l erreur', async () => {
    const c = build();
    c.titleCtrl.setValue('Valid title');
    moduleService.create.and.returnValue(throwError(() => ({ error: { message: 'srv' } })));
    await m(c).submit();
    expect(toaster.error).toHaveBeenCalledWith('srv');
  });

  // ===== remove =====

  it('remove réservé aux admins', async () => {
    const c = build('m');
    await c.ngOnInit();
    await m(c).remove();
    expect(moduleService.delete).not.toHaveBeenCalled();
    auth.admin.set(true);
    await m(c).remove();
    expect(moduleService.delete).toHaveBeenCalledWith(3);
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
  });

  // ===== traductions =====

  it('addTranslation crée puis ouvre l éditeur de la traduction', async () => {
    const c = build('m');
    await c.ngOnInit();
    m(c).newTranslationLang.set('de');
    await m(c).addTranslation();
    expect(moduleService.createTranslation).toHaveBeenCalledWith(3, 'de');
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial', 'module', 'm-de', 'edit']);
  });

  it('addTranslation sans slug renvoyé pose une erreur inline', async () => {
    const c = build('m');
    await c.ngOnInit();
    moduleService.createTranslation.and.returnValue(of({ data: null, message: 'no' } as any));
    m(c).newTranslationLang.set('de');
    await m(c).addTranslation();
    expect(m(c).translationError()).toBe('no');
  });

  it('addTranslation no-op sans langue ou hors édition', async () => {
    const c = build();
    m(c).newTranslationLang.set('');
    await m(c).addTranslation();
    expect(moduleService.createTranslation).not.toHaveBeenCalled();
  });

  it('linkCandidate rattache puis recharge les traductions et réinitialise la recherche', async () => {
    const c = build('m');
    await c.ngOnInit();
    moduleService.listTranslations.and.returnValue(of([{ language: 'en', slug: 'm-en', title: 'M' }] as any));
    m(c).linkSearchTerm.set('foo');
    await m(c).linkCandidate({ slug: 'cand', title: 'Cand' } as any);
    expect(moduleService.linkTranslation).toHaveBeenCalledWith(3, 'cand');
    expect(toaster.success).toHaveBeenCalled();
    expect(m(c).linkSearchTerm()).toBe('');
    expect(m(c).linkSearchResults()).toEqual([]);
  });

  it('linkCandidate remonte l erreur inline', async () => {
    const c = build('m');
    await c.ngOnInit();
    moduleService.linkTranslation.and.returnValue(throwError(() => ({ error: { message: 'link-fail' } })));
    await m(c).linkCandidate({ slug: 'cand' } as any);
    expect(m(c).translationError()).toBe('link-fail');
  });

  // ===== recherche autocomplete (debounce) =====

  it('onLinkSearchTermChange ignore les termes < 2 caractères', () => {
    const c = build('m');
    m(c).linkSearchLang.set('en');
    m(c).onLinkSearchTermChange('a');
    expect(m(c).linkSearchResults()).toEqual([]);
    expect(m(c).linkSearched()).toBeFalse();
  });

  it('onLinkSearchTermChange pousse le terme dans le pipeline pour un terme valide', () => {
    const c = build('m');
    m(c).linkSearchLang.set('en');
    spyOn(m(c).linkSearch$, 'next');
    m(c).onLinkSearchTermChange('fusion');
    expect(m(c).linkSearch$.next).toHaveBeenCalledWith('fusion');
  });

  it('onLinkSearchLangChange réinitialise et relance si terme suffisant', () => {
    const c = build('m');
    m(c).linkSearchTerm.set('fusion');
    spyOn(m(c).linkSearch$, 'next');
    m(c).onLinkSearchLangChange('de');
    expect(m(c).linkSearchLang()).toBe('de');
    expect(m(c).linkSearch$.next).toHaveBeenCalledWith('fusion');
  });

  // ===== export =====

  it('exportModule télécharge l archive (MODDER+)', async () => {
    const c = build('m');
    await c.ngOnInit();
    m(c).exportWithTranslations.set(true);
    await m(c).exportModule();
    expect(transfer.exportModule).toHaveBeenCalledWith(3, true);
  });

  it('exportModule no-op si non modder', async () => {
    const c = build('m');
    await c.ngOnInit();
    auth.moddeur.set(false);
    await m(c).exportModule();
    expect(transfer.exportModule).not.toHaveBeenCalled();
  });

  it('exportModule remonte l erreur', async () => {
    const c = build('m');
    await c.ngOnInit();
    transfer.exportModule.and.returnValue(throwError(() => ({ error: { message: 'exp-fail' } })));
    await m(c).exportModule();
    expect(toaster.error).toHaveBeenCalledWith('exp-fail');
  });
});
