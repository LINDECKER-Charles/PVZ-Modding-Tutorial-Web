import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { signal } from '@angular/core';
import { of, throwError } from 'rxjs';

import { TopicEditorComponent } from './topic-editor';
import { TopicService } from '../../../services/request/forum/topic.service';
import { ForumCategoryService } from '../../../services/request/forum/forum-category.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { TopicDetail, CategoryDto, ServiceResult, ServiceResultData } from '../../../models/forum/forum.model';

function makeCategory(over: Partial<CategoryDto> = {}): CategoryDto {
  return { id: 1, slug: 'cat', name: 'Cat', order: 0, ...over };
}

function makeTopic(over: Partial<TopicDetail> = {}): TopicDetail {
  return {
    id: 11,
    slug: 'my-topic',
    title: 'My topic',
    type: 'question',
    status: 'published',
    bodyMarkdown: '# body',
    author: { id: 1, username: 'a', slug: 'a', role: 'USER' } as unknown as TopicDetail['author'],
    categoryName: 'Cat',
    tags: ['x', 'y'],
    snippets: [{ title: 'S', fileName: 'f.cs', language: 'csharp', code: 'code', order: 0 } as unknown as TopicDetail['snippets'][number]],
    reactions: [],
    viewCount: 0,
    score: 0,
    myVote: null,
    isPinned: false,
    isLocked: false,
    createdAt: '2026-01-01T00:00:00Z',
    language: 'fr',
    translations: [{ language: 'en', slug: 'my-topic-en', title: 'My topic' } as unknown as NonNullable<TopicDetail['translations']>[number]],
    ...over,
  };
}

describe('TopicEditorComponent (logic)', () => {
  let topicService: jasmine.SpyObj<TopicService>;
  let toaster: jasmine.SpyObj<ToastService>;
  let router: jasmine.SpyObj<Router>;
  let isModdeur: ReturnType<typeof signal<boolean>>;
  let categoryList: CategoryDto[];

  function build(opts: { slug?: string | null; queryTitle?: string | null } = {}): TopicEditorComponent {
    const { slug = null, queryTitle = null } = opts;

    categoryList = [makeCategory()];

    topicService = jasmine.createSpyObj<TopicService>('TopicService', [
      'getBySlug', 'create', 'update', 'linkTranslation',
    ]);
    topicService.getBySlug.and.returnValue(of(makeTopic()));
    topicService.create.and.returnValue(of({ message: 'ok', data: 'new-slug' } as ServiceResultData<string>));
    topicService.update.and.returnValue(of({ message: 'upd' } as ServiceResult));
    topicService.linkTranslation.and.returnValue(of({} as ServiceResult));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);
    router = jasmine.createSpyObj<Router>('Router', ['navigate']);
    router.navigate.and.resolveTo(true);
    isModdeur = signal(false);

    TestBed.configureTestingModule({
      imports: [TopicEditorComponent],
      providers: [
        ...commonTestProviders(),
        { provide: TopicService, useValue: topicService },
        { provide: ForumCategoryService, useValue: { list: () => of(categoryList) } },
        { provide: AuthService, useValue: { isModdeurSignal: isModdeur } },
        { provide: LanguageService, useValue: { current: () => 'en', languages: () => [] } },
        { provide: ToastService, useValue: toaster },
        { provide: MarkdownService, useValue: { render: (s: string) => `<p>${s ?? ''}</p>` } },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap(slug ? { slug } : {}),
              queryParamMap: convertToParamMap(queryTitle ? { title: queryTitle } : {}),
            },
          },
        },
        { provide: Router, useValue: router },
      ],
    });

    return TestBed.createComponent(TopicEditorComponent).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== init création =====

  it('initialise en mode création (type question, langue utilisateur, catégories)', async () => {
    const c = build();
    await c.ngOnInit();
    expect(c.isEdit()).toBeFalse();
    expect(c.type()).toBe('question');
    expect(c.contentLanguageCtrl.value).toBe('en');
    expect(c.categories().length).toBe(1);
    expect(c.loading()).toBeFalse();
  });

  it('pré-remplit le titre depuis le queryParam (pont « discuter ce cours »)', async () => {
    const c = build({ queryTitle: 'Discuss the SunPea course' });
    await c.ngOnInit();
    expect(c.titleCtrl.value).toBe('Discuss the SunPea course');
  });

  it('toaste une erreur si le chargement des catégories échoue', async () => {
    const c = build();
    (c as unknown as { categoryService: Pick<ForumCategoryService, 'list'> }).categoryService =
      { list: () => throwError(() => ({ error: { message: 'cat-fail' } })) };
    await c.ngOnInit();
    expect(toaster.error).toHaveBeenCalledWith('cat-fail');
  });

  // ===== init édition =====

  it('charge le topic en édition et applique ses champs', async () => {
    const c = build({ slug: 'my-topic' });
    await c.ngOnInit();
    expect(c.isEdit()).toBeTrue();
    expect(c.titleCtrl.value).toBe('My topic');
    expect(c.bodyCtrl.value).toBe('# body');
    expect(c.contentLanguageCtrl.value).toBe('fr');
    expect(c.tags()).toEqual(['x', 'y']);
    expect(c.snippets.length).toBe(1);
    expect(c.form.value.categoryId).toBe(1); // résolu depuis categoryName "Cat"
    expect(c.translations().length).toBe(1);
    expect(c.editTopicSlug()).toBe('my-topic');
  });

  it('redirige vers le forum si le topic est introuvable', async () => {
    const c = build({ slug: 'ghost' });
    topicService.getBySlug.and.returnValue(throwError(() => ({ error: { message: '404' } })));
    await c.ngOnInit();
    expect(toaster.error).toHaveBeenCalledWith('404');
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum']);
  });

  // ===== type gating =====

  it('selectType respecte le gating modder et le verrou édition', () => {
    const c = build();
    c.selectType('tutorial');
    expect(c.type()).toBe('question'); // bloqué (pas modder)
    isModdeur.set(true);
    c.selectType('tutorial');
    expect(c.type()).toBe('tutorial');
    c.isEdit.set(true);
    c.selectType('question');
    expect(c.type()).toBe('tutorial'); // verrouillé en édition
  });

  it('typeLabel mappe chaque type sur sa clé i18n', () => {
    const c = build();
    // Catalogue vide en test : `instant` rend la clé telle quelle (cf. test-setup).
    expect(c.typeLabel('tutorial')).toBe('forum.types.tutorial');
    expect(c.typeLabel('question')).toBe('forum.types.question');
  });

  // ===== tags =====

  it('addTagFromInput normalise, dédoublonne et borne à MAX_TAGS', () => {
    const c = build();
    c.tagInput = 'Foo, BAR, foo,  ';
    c.addTagFromInput();
    expect(c.tags()).toEqual(['foo', 'bar']);
    expect(c.tagInput).toBe('');

    c.tags.set(Array.from({ length: 8 }, (_, i) => `t${i}`));
    c.tagInput = 'extra';
    c.addTagFromInput();
    expect(c.tags().length).toBe(8);
    expect(c.tagsFull).toBeTrue();
  });

  it('onTagKeydown ajoute sur Enter et retire sur Backspace vide', () => {
    const c = build();
    c.tags.set(['a', 'b']);
    c.tagInput = 'c';
    const enter = new KeyboardEvent('keydown', { key: 'Enter' });
    spyOn(enter, 'preventDefault');
    c.onTagKeydown(enter);
    expect(enter.preventDefault).toHaveBeenCalled();
    expect(c.tags()).toEqual(['a', 'b', 'c']);

    c.tagInput = '';
    c.onTagKeydown(new KeyboardEvent('keydown', { key: 'Backspace' }));
    expect(c.tags()).toEqual(['a', 'b']);
  });

  it('removeTag retire le tag ciblé', () => {
    const c = build();
    c.tags.set(['a', 'b', 'c']);
    c.removeTag('b');
    expect(c.tags()).toEqual(['a', 'c']);
  });

  // ===== snippets =====

  it('addSnippet ajoute jusqu à MAX_SNIPPETS puis sature', () => {
    const c = build();
    c.addSnippet();
    expect(c.snippets.length).toBe(1);
    for (let i = 0; i < 25; i++) c.addSnippet();
    expect(c.snippets.length).toBe(20);
    expect(c.snippetsFull).toBeTrue();
  });

  it('removeSnippet retire par index', () => {
    const c = build();
    c.addSnippet();
    c.addSnippet();
    c.removeSnippet(0);
    expect(c.snippets.length).toBe(1);
  });

  // ===== image markdown =====

  it('onImageUploaded insère le markdown image et nettoie l alt', () => {
    const c = build();
    c.bodyCtrl.setValue('');
    c.onImageUploaded({ url: 'http://i/1.png', alt: '[wow]' } as Parameters<TopicEditorComponent['onImageUploaded']>[0]);
    expect(c.bodyCtrl.value).toBe('![wow](http://i/1.png)');
    expect(c.imagePanelOpen()).toBeFalse();

    c.bodyCtrl.setValue('texte ');
    c.onImageUploaded({ url: 'http://i/2.png', alt: 'b' } as Parameters<TopicEditorComponent['onImageUploaded']>[0]);
    expect(c.bodyCtrl.value).toContain('texte\n\n![b](http://i/2.png)');
  });

  it('toggleImagePanel bascule l état', () => {
    const c = build();
    expect(c.imagePanelOpen()).toBeFalse();
    c.toggleImagePanel();
    expect(c.imagePanelOpen()).toBeTrue();
  });

  // ===== preview markdown =====

  it('met à jour bodyPreview quand le corps change', async () => {
    const c = build();
    await c.ngOnInit();
    c.bodyCtrl.setValue('hello');
    expect(c.bodyPreview()).toBe('<p>hello</p>');
  });

  // ===== soumission création =====

  it('submit (création, publish) crée puis navigue vers la page publique', async () => {
    const c = build();
    await c.ngOnInit();
    c.titleCtrl.setValue('Valid title');
    c.bodyCtrl.setValue('body');
    c.form.get('publish')!.setValue(true);
    c.tags.set(['t1']);
    await c.submit();

    const req = topicService.create.calls.mostRecent().args[0];
    expect(req.title).toBe('Valid title');
    expect(req.publish).toBeTrue();
    expect(req.tags).toEqual(['t1']);
    expect(req.type).toBe('question');
    expect(toaster.success).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum', 'new-slug']);
    expect(c.submitting()).toBeFalse();
  });

  it('submit (création, brouillon) reste dans l éditeur', async () => {
    const c = build();
    await c.ngOnInit();
    c.titleCtrl.setValue('Valid title');
    c.bodyCtrl.setValue('body');
    c.form.get('publish')!.setValue(false);
    await c.submit();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum', 'new-slug', 'edit']);
  });

  it('submit (création sans slug renvoyé) retombe sur le forum', async () => {
    const c = build();
    await c.ngOnInit();
    topicService.create.and.returnValue(of({ message: 'ok', data: null } as ServiceResultData<string>));
    c.titleCtrl.setValue('Valid title');
    c.bodyCtrl.setValue('body');
    await c.submit();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum']);
  });

  it('submit refuse un formulaire invalide et marque les champs', async () => {
    const c = build();
    await c.ngOnInit();
    c.titleCtrl.setValue('ab'); // < TITLE_MIN
    await c.submit();
    expect(topicService.create).not.toHaveBeenCalled();
    expect(toaster.error).toHaveBeenCalled();
    expect(c.titleCtrl.touched).toBeTrue();
  });

  it('submit remonte une erreur API via le toaster', async () => {
    const c = build();
    await c.ngOnInit();
    c.titleCtrl.setValue('Valid title');
    c.bodyCtrl.setValue('body');
    topicService.create.and.returnValue(throwError(() => ({ error: { message: 'srv' } })));
    await c.submit();
    expect(toaster.error).toHaveBeenCalledWith('srv');
    expect(c.submitting()).toBeFalse();
  });

  // ===== soumission édition =====

  it('submit (édition) appelle update avec l id et navigue vers le slug', async () => {
    const c = build({ slug: 'my-topic' });
    await c.ngOnInit();
    c.titleCtrl.setValue('Edited title');
    await c.submit();
    const [id, req] = topicService.update.calls.mostRecent().args;
    expect(id).toBe(11);
    expect(req.title).toBe('Edited title');
    expect(toaster.success).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum', 'my-topic']);
  });

  // ===== collectSnippets via création =====

  it('collecte les snippets avec ordre auto et champs optionnels nettoyés', async () => {
    const c = build();
    await c.ngOnInit();
    c.titleCtrl.setValue('Valid title');
    c.bodyCtrl.setValue('body');
    c.addSnippet();
    c.snippets.at(0).patchValue({ title: ' T ', fileName: '', language: 'lua', code: 'print()' });
    await c.submit();
    const req = topicService.create.calls.mostRecent().args[0];
    expect(req.snippets!.length).toBe(1);
    expect(req.snippets![0]).toEqual(jasmine.objectContaining({ language: 'lua', code: 'print()', order: 0, title: 'T' }));
    expect(req.snippets![0].fileName).toBeUndefined();
  });

  // ===== link translation =====

  it('linkTranslation rattache puis recharge le topic', async () => {
    const c = build({ slug: 'my-topic' });
    await c.ngOnInit();
    topicService.getBySlug.calls.reset();
    c.linkTargetSlug.set('  other-slug ');
    await c.linkTranslation();
    expect(topicService.linkTranslation).toHaveBeenCalledWith(11, 'other-slug');
    expect(toaster.success).toHaveBeenCalled();
    expect(c.linkTargetSlug()).toBe('');
    expect(c.linkPanelOpen()).toBeFalse();
    expect(topicService.getBySlug).toHaveBeenCalled();
  });

  it('linkTranslation ignoré sans cible ou hors édition', async () => {
    const c = build();
    await c.ngOnInit();
    c.linkTargetSlug.set('');
    await c.linkTranslation();
    expect(topicService.linkTranslation).not.toHaveBeenCalled();
  });

  it('linkTranslation remonte une erreur', async () => {
    const c = build({ slug: 'my-topic' });
    await c.ngOnInit();
    topicService.linkTranslation.and.returnValue(throwError(() => ({ error: { message: 'link-fail' } })));
    c.linkTargetSlug.set('other');
    await c.linkTranslation();
    expect(toaster.error).toHaveBeenCalledWith('link-fail');
    expect(c.linking()).toBeFalse();
  });

  it('onLinkTargetInput et toggleLinkPanel pilotent le panneau', () => {
    const c = build();
    c.onLinkTargetInput({ target: { value: 'abc' } } as unknown as Event);
    expect(c.linkTargetSlug()).toBe('abc');
    c.toggleLinkPanel();
    expect(c.linkPanelOpen()).toBeTrue();
  });

  // ===== divers =====

  it('nativeName retombe sur le code inconnu', () => {
    const c = build();
    expect(c.nativeName('zz-XX')).toBe('zz-XX');
  });

  it('canSubmit reflète la validité du formulaire', async () => {
    const c = build();
    await c.ngOnInit();
    expect(c.canSubmit).toBeFalse();
    c.titleCtrl.setValue('Valid title');
    c.bodyCtrl.setValue('body');
    expect(c.canSubmit).toBeTrue();
  });

  it('contentLanguageOptions retombe sur la liste statique sans API', () => {
    const c = build();
    expect(c.contentLanguageOptions().length).toBeGreaterThan(0);
  });

  it('cancel (édition) navigue vers le slug', async () => {
    const c = build({ slug: 'my-topic' });
    await c.ngOnInit();
    c.cancel();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum', 'my-topic']);
  });

  it('cancel (création) navigue vers le forum', async () => {
    const c = build();
    await c.ngOnInit();
    router.navigate.calls.reset();
    c.cancel();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum']);
  });
});
