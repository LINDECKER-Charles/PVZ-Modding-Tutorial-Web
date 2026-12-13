import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID, signal } from '@angular/core';
import { ActivatedRoute, ParamMap, Router, convertToParamMap } from '@angular/router';
import { of, throwError, Subject } from 'rxjs';

import { LessonDetailComponent } from './lesson-detail';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { ProgressService } from '../../../services/request/tutorial/progress.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { LanguageService } from '../../../services/core/language';
import { commonTestProviders } from '../../../../testing/test-setup';
import { LessonDetail, ServiceResult, UserPreview } from '../../../models/tutorial/tutorial.model';

function makeLesson(over: Partial<LessonDetail> = {}): LessonDetail {
  return {
    id: 10, slug: 'l1', title: 'Lesson 1', moduleSlug: 'm', status: 'published',
    author: { id: 1, username: 'Author', slug: 'author', role: 'MODDEUR' } as unknown as LessonDetail['author'],
    contentBlocks: [], bodyMarkdown: '', difficulty: 2,
    createdAt: '2026-01-01T00:00:00Z',
    ...over,
  } as LessonDetail;
}

describe('LessonDetailComponent (logic)', () => {
  let lessonService: jasmine.SpyObj<LessonService>;
  let progress: { progress: ReturnType<typeof signal<Map<number, 'done' | 'in_progress'>>>; getProgress: jasmine.Spy; setProgress: jasmine.Spy };
  let toaster: jasmine.SpyObj<ToastService>;
  let router: jasmine.SpyObj<Router>;
  let auth: {
    moddeur: ReturnType<typeof signal<boolean>>;
    admin: ReturnType<typeof signal<boolean>>;
    logged: ReturnType<typeof signal<boolean>>;
    ready: ReturnType<typeof signal<boolean>>;
  };
  let paramMap: Subject<ParamMap>;

    function build(): LessonDetailComponent {
    paramMap = new Subject();
    lessonService = jasmine.createSpyObj<LessonService>('LessonService', ['getBySlug', 'update', 'delete', 'startDiscussion']);
    lessonService.getBySlug.and.returnValue(of(makeLesson()));
    lessonService.update.and.returnValue(of({} as ServiceResult));
    lessonService.delete.and.returnValue(of({} as ServiceResult));
    lessonService.startDiscussion.and.returnValue(of({ slug: 'topic-slug' }));

    progress = {
      progress: signal(new Map<number, 'done' | 'in_progress'>()),
      getProgress: jasmine.createSpy('getProgress').and.returnValue(of([])),
      setProgress: jasmine.createSpy('setProgress').and.returnValue(of({})),
    };

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);
    router = jasmine.createSpyObj<Router>('Router', ['navigate']);
    router.navigate.and.resolveTo(true);
    auth = { moddeur: signal(true), admin: signal(false), logged: signal(true), ready: signal(true) };

    TestBed.configureTestingModule({
      imports: [LessonDetailComponent],
      providers: [
        ...commonTestProviders(),
        { provide: LessonService, useValue: lessonService },
        { provide: ProgressService, useValue: progress },
        { provide: ToastService, useValue: toaster },
        {
          provide: MarkdownService,
          useValue: {
            render: (s: string) => `<p>${s ?? ''}</p>`,
            headingTexts: (s?: string) =>
              (s ?? '').split('\n').filter((line) => line.startsWith('## ')).map((line) => line.slice(3)),
          },
        },
        { provide: LanguageService, useValue: { current: () => 'en' } },
        { provide: PLATFORM_ID, useValue: 'server' }, // évite buildToc/DOM
        {
          provide: AuthService,
          useValue: {
            isModdeurSignal: auth.moddeur, isAdminSignal: auth.admin, isLoggedSignal: auth.logged,
            isReadySignal: auth.ready,
          },
        },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: { paramMap: paramMap.asObservable() } },
      ],
    });

    return TestBed.createComponent(LessonDetailComponent).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  async function load(c: LessonDetailComponent, slug = 'l1'): Promise<void> {
    await c.ngOnInit();
    paramMap.next(convertToParamMap({ slug }));
    await Promise.resolve();
    await Promise.resolve();
  }

  // ===== load =====

  it('charge la leçon au changement de slug + progression si connecté', async () => {
    const c = build();
    await load(c);
    expect(lessonService.getBySlug).toHaveBeenCalledWith('l1', true); // modder => includeDrafts
    expect(c['lesson']()?.id).toBe(10);
    expect(progress.getProgress).toHaveBeenCalledWith('m');
    expect(c['loading']()).toBeFalse();
  });

  it('tire le sommaire des données (rendu serveur) : ordre des blocs, ids uniques', async () => {
    const c = build();
    lessonService.getBySlug.and.returnValue(of(makeLesson({
      contentBlocks: [
        { id: 2, order: 2, type: 'callout', calloutVariant: 'tip', markdown: '## Astuce' },
        { id: 1, order: 1, type: 'markdown', markdown: '## Étape un\n\n## Étape un' },
        { id: 3, order: 3, type: 'code', code: '## pas un titre' },
      ],
    } as Partial<LessonDetail>)));
    await load(c);
    expect(c['toc']()).toEqual([
      { id: 'etape-un', text: 'Étape un' },
      { id: 'etape-un-2', text: 'Étape un' },
      { id: 'astuce', text: 'Astuce' },
    ]);
  });

  it('ne charge pas la progression pour un anonyme', async () => {
    const c = build();
    auth.logged.set(false);
    await load(c);
    expect(progress.getProgress).not.toHaveBeenCalled();
  });

  it('session restaurée après l hydratation : recharge une fois avec brouillons et progression, sans repasser par le chargement', async () => {
    const c = build();
    auth.moddeur.set(false);
    auth.logged.set(false);
    auth.ready.set(false);
    await load(c);
    expect(lessonService.getBySlug).toHaveBeenCalledOnceWith('l1', false);
    expect(progress.getProgress).not.toHaveBeenCalled();

    auth.moddeur.set(true);
    auth.logged.set(true);
    auth.ready.set(true);
    TestBed.tick();
    expect(c['loading']()).withContext('leçon affichée conservée pendant le rechargement').toBeFalse();
    await Promise.resolve();
    await Promise.resolve();

    expect(lessonService.getBySlug).toHaveBeenCalledTimes(2);
    expect(lessonService.getBySlug.calls.mostRecent().args).toEqual(['l1', true]);
    expect(progress.getProgress).toHaveBeenCalledWith('m');

    TestBed.tick();
    expect(lessonService.getBySlug).withContext('un seul rechargement').toHaveBeenCalledTimes(2);
  });

  it('session en cours de résolution : pas de rechargement tant que le statut n est pas tranché', async () => {
    const c = build();
    await load(c);
    auth.logged.set(false);
    auth.ready.set(false); // refresh de jeton en vol
    TestBed.tick();
    auth.logged.set(true);
    auth.ready.set(true);
    TestBed.tick();
    expect(lessonService.getBySlug).toHaveBeenCalledTimes(1);
  });

  it('précédent/suivant enchaînés : une réponse plus ancienne n écrase pas la plus récente', async () => {
    const c = build();
    const first = new Subject<LessonDetail>();
    const second = new Subject<LessonDetail>();
    lessonService.getBySlug.and.returnValues(first, second);
    await c.ngOnInit();
    paramMap.next(convertToParamMap({ slug: 'l1' }));
    paramMap.next(convertToParamMap({ slug: 'l2' }));

    second.next(makeLesson({ id: 20, slug: 'l2' }));
    second.complete();
    await Promise.resolve(); await Promise.resolve();
    first.next(makeLesson({ id: 10, slug: 'l1' }));
    first.complete();
    await Promise.resolve(); await Promise.resolve();

    expect(c['lesson']()?.slug).toBe('l2');
    expect(c['loading']()).toBeFalse();
  });

  it('404 marque notFound', async () => {
    const c = build();
    lessonService.getBySlug.and.returnValue(throwError(() => ({ status: 404 })));
    await load(c);
    expect(c['notFound']()).toBeTrue();
  });

  it('erreur non-404 toaste', async () => {
    const c = build();
    lessonService.getBySlug.and.returnValue(throwError(() => ({ status: 500, error: { message: 'boom' } })));
    await load(c);
    expect(toaster.error).toHaveBeenCalledWith('boom');
  });

  it('404 : pas de console.error (état attendu), notFound posé', async () => {
    const errorSpy = spyOn(console, 'error');
    const c = build();
    lessonService.getBySlug.and.returnValue(throwError(() => ({ status: 404 })));
    await load(c);
    expect(c['notFound']()).toBeTrue();
    expect(errorSpy).not.toHaveBeenCalled();
  });

  it('500 : console.error appelé', async () => {
    const errorSpy = spyOn(console, 'error');
    const c = build();
    lessonService.getBySlug.and.returnValue(throwError(() => ({ status: 500 })));
    await load(c);
    expect(errorSpy).toHaveBeenCalled();
  });

  // ===== computed =====

  it('blocks : contentBlocks prioritaire, sinon fallback markdown, sinon vide', async () => {
    const c = build();
    lessonService.getBySlug.and.returnValue(of(makeLesson({ contentBlocks: [{ id: 1, order: 0, type: 'markdown', markdown: 'x' } as unknown as LessonDetail['contentBlocks'][number]] })));
    await load(c);
    expect(c['blocks']().length).toBe(1);

    lessonService.getBySlug.and.returnValue(of(makeLesson({ contentBlocks: [], bodyMarkdown: 'legacy' })));
    paramMap.next(convertToParamMap({ slug: 'l2' }));
    await Promise.resolve(); await Promise.resolve();
    const blocks = c['blocks']();
    expect(blocks[0].markdown).toBe('legacy');
  });

  it('isDone reflète la progression', async () => {
    const c = build();
    await load(c);
    expect(c['isDone']()).toBeFalse();
    progress.progress.set(new Map([[10, 'done']]));
    expect(c['isDone']()).toBeTrue();
  });

  it('difficulty borné 1..3, null si absent', async () => {
    const c = build();
    lessonService.getBySlug.and.returnValue(of(makeLesson({ difficulty: 5 })));
    await load(c);
    expect(c['difficulty']()).toBe(3);

    lessonService.getBySlug.and.returnValue(of(makeLesson({ difficulty: null as unknown as LessonDetail['difficulty'] })));
    paramMap.next(convertToParamMap({ slug: 'l2' }));
    await Promise.resolve(); await Promise.resolve();
    expect(c['difficulty']()).toBeNull();
  });

  it('canPublish : modder + non publié', async () => {
    const c = build();
    lessonService.getBySlug.and.returnValue(of(makeLesson({ status: 'draft' })));
    await load(c);
    expect(c['canPublish']()).toBeTrue();
    auth.moddeur.set(false);
    expect(c['canPublish']()).toBeFalse();
  });

  it('modderCount défaut 0', async () => {
    const c = build();
    await load(c);
    expect(c['modderCount']()).toBe(0);
  });

  // ===== displayName =====

  it('displayName', () => {
    const c = build();
    expect(c['displayName'](null)).toBe('tutorial.lesson.unknownAuthor');
    expect(c['displayName']({ username: ' ', slug: 's' } as unknown as UserPreview)).toBe('s');
  });

  // ===== markComplete =====

  it('markComplete enregistre la progression', async () => {
    const c = build();
    await load(c);
    await c['markComplete']();
    expect(progress.setProgress).toHaveBeenCalledWith(10, 'done');
    expect(toaster.success).toHaveBeenCalled();
  });

  it('markComplete remonte l erreur', async () => {
    const c = build();
    await load(c);
    progress.setProgress.and.returnValue(throwError(() => ({ error: { message: 'p-fail' } })));
    await c['markComplete']();
    expect(toaster.error).toHaveBeenCalledWith('p-fail');
  });

  // ===== discuss =====

  it('discuss navigue vers le topic existant sans créer', async () => {
    const c = build();
    lessonService.getBySlug.and.returnValue(of(makeLesson({ discussionTopicSlug: 'existing' } as Partial<LessonDetail>)));
    await load(c);
    await c['discuss']();
    expect(lessonService.startDiscussion).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum', 'existing']);
  });

  it('discuss crée la discussion puis navigue', async () => {
    const c = build();
    await load(c);
    await c['discuss']();
    expect(lessonService.startDiscussion).toHaveBeenCalledWith(10);
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum', 'topic-slug']);
  });

  it('discuss remonte l erreur', async () => {
    const c = build();
    await load(c);
    lessonService.startDiscussion.and.returnValue(throwError(() => ({ error: { message: 'd-fail' } })));
    await c['discuss']();
    expect(toaster.error).toHaveBeenCalledWith('d-fail');
  });

  // ===== publish / remove =====

  it('publish publie puis recharge', async () => {
    const c = build();
    await load(c);
    lessonService.getBySlug.calls.reset();
    await c['publish']();
    expect(lessonService.update).toHaveBeenCalledWith(10, { status: 'published' });
    expect(lessonService.getBySlug).toHaveBeenCalled();
  });

  it('remove supprime puis navigue vers le tutoriel', async () => {
    const c = build();
    await load(c);
    await c['remove']();
    expect(lessonService.delete).toHaveBeenCalledWith(10);
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
  });

  it('run remonte l erreur', async () => {
    const c = build();
    await load(c);
    lessonService.update.and.returnValue(throwError(() => ({ error: { message: 'u-fail' } })));
    await c['publish']();
    expect(toaster.error).toHaveBeenCalledWith('u-fail');
    expect(c['mutating']()).toBeFalse();
  });

  it('scrollTo no-op côté serveur', () => {
    const c = build();
    const ev = new Event('click');
    spyOn(ev, 'preventDefault');
    expect(() => c['scrollTo'](ev, 'sec')).not.toThrow();
    expect(ev.preventDefault).toHaveBeenCalled();
  });
});
