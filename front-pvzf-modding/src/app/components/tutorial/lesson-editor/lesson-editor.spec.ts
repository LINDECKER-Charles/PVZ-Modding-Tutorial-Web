import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { LessonEditorComponent } from './lesson-editor';
import { buildPaletteGroups } from './block-palette/block-palette';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import { CdkDragDrop } from '@angular/cdk/drag-drop';
import { LessonDetail } from '../../../models/tutorial/tutorial.model';

/**
 * Tests d'orchestration de l'éditeur : hero/badge/SunPicker/barre sticky (#29),
 * chargement/hydratation, DnD canvas + queue, soumission et suppression.
 *
 * Le mapping pur est couvert par `lesson-block-mapper.spec.ts`, la palette par
 * `block-palette/block-palette.spec.ts` et l'édition des médias d'un bloc par
 * `block-images-editor/block-images-editor.spec.ts`.
 */
function lessonDetail(over: Partial<LessonDetail> = {}): LessonDetail {
  return {
    id: 42,
    slug: 'first-plugin',
    moduleId: 7,
    title: 'Your first plugin project',
    summary: 'Scaffold a class library.',
    language: 'en',
    status: 'draft',
    difficulty: 2,
    contentBlocks: [{ id: 1, order: 0, type: 'markdown', markdown: '## Hello' }],
    ...over,
  } as LessonDetail;
}

/** Items de palette réels (mêmes groupes que BlockPaletteComponent). */
const PALETTE_ITEMS = buildPaletteGroups().flatMap((g) => g.items);

describe('LessonEditorComponent', () => {
  let fixture: ComponentFixture<LessonEditorComponent>;
  let component: LessonEditorComponent;

  let getBySlug: jasmine.Spy;
  let update: jasmine.Spy;
  let isAdmin: ReturnType<typeof signal<boolean>>;
  let snapshotParams: Record<string, string>;

  const blocks = () => component['store'].blocks();

  function configure(params: Record<string, string>): void {
    snapshotParams = params;
    isAdmin = signal(false);
    getBySlug = jasmine.createSpy('getBySlug').and.returnValue(of(lessonDetail()));
    update = jasmine.createSpy('update').and.returnValue(of({}));

    TestBed.configureTestingModule({
      imports: [LessonEditorComponent, TranslateModule.forRoot()],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideHttpClient(withXhr()),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(snapshotParams) } },
        },
        {
          provide: LessonService,
          useValue: {
            getBySlug,
            update,
            create: jasmine.createSpy('create').and.returnValue(of({ data: 'slug' })),
            delete: jasmine.createSpy('delete').and.returnValue(of({})),
            uploadMedia: jasmine.createSpy('uploadMedia').and.returnValue(of({ url: 'u' })),
          },
        },
        { provide: AuthService, useValue: { isAdminSignal: () => isAdmin() } },
        {
          provide: ToastService,
          useValue: {
            success: jasmine.createSpy('success'),
            error: jasmine.createSpy('error'),
          },
        },
        { provide: LanguageService, useValue: { current: () => 'en' } },
      ],
    });

    fixture = TestBed.createComponent(LessonEditorComponent);
    component = fixture.componentInstance;
  }

  /** Démarre en mode édition (slug) et attend la résolution de getBySlug. */
  async function startEdit(over: Partial<LessonDetail> = {}): Promise<void> {
    getBySlug.and.returnValue(of(lessonDetail(over)));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  describe('mode création (moduleId)', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    it('crée le composant et seed un bloc markdown', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      expect(component).toBeTruthy();
      expect(blocks().length).toBe(1);
      expect(component['isEdit']()).toBeFalse();
    });

    it('hero : clé « new » sans titre, « editing » dès qu un titre est saisi', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      expect(component['heroTitleKey']()).toBe('tutorial.lessonEditor.heroNew');

      component['titleCtrl'].setValue('Hooking Awake');
      expect(component['liveTitle']()).toBe('Hooking Awake');
      expect(component['heroTitleKey']()).toBe('tutorial.lessonEditor.heroEditing');
    });

    it('SunPicker : onDifficultyPick borne 1..3 et écrit le contrôle', async () => {
      fixture.detectChanges();
      await fixture.whenStable();

      component['onDifficultyPick'](2);
      expect(component['difficultyCtrl'].value).toBe('2');
      expect(component['difficultyValue']()).toBe(2);

      component['onDifficultyPick'](9); // clampé à 3
      expect(component['difficultyCtrl'].value).toBe('3');
      expect(component['difficultyValue']()).toBe(3);
    });

    it('clearDifficulty remet « aucune » (0 côté SunPicker)', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['onDifficultyPick'](3);
      component['clearDifficulty']();
      expect(component['difficultyCtrl'].value).toBe('');
      expect(component['difficultyValue']()).toBe(0);
    });

    it('setStatus est inerte hors édition (statut piloté par publish)', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['setStatus']('published');
      expect(component['currentStatus']()).toBe('draft');
    });

    it('editSlug est null : pas de lien live preview', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      expect(component['editSlug']).toBeNull();
    });
  });

  describe('mode édition (slug)', () => {
    beforeEach(() => configure({ slug: 'first-plugin' }));

    it('hydrate le hero, le badge et la difficulté depuis la leçon', async () => {
      await startEdit({ status: 'published', title: 'Edited title', difficulty: 3 });
      expect(component['isEdit']()).toBeTrue();
      expect(component['liveTitle']()).toBe('Edited title');
      expect(component['currentStatus']()).toBe('published');
      expect(component['isPublished']()).toBeTrue();
      expect(component['difficultyValue']()).toBe(3);
      expect(component['editSlug']).toBe('first-plugin');
    });

    it('setStatus bascule draft <-> published et synchronise le contrôle', async () => {
      await startEdit({ status: 'draft' });
      component['setStatus']('published');
      expect(component['currentStatus']()).toBe('published');
      expect(component['form'].get('status')!.value).toBe('published');

      component['setStatus']('draft');
      expect(component['currentStatus']()).toBe('draft');
      expect(component['form'].get('status')!.value).toBe('draft');
    });

    it('difficulté nulle => 0 (badge SunPicker vide)', async () => {
      await startEdit({ difficulty: null });
      expect(component['difficultyValue']()).toBe(0);
    });
  });

  describe('tail drop-zone (#29)', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    it('un item de palette déposé en queue est ajouté en fin de canvas', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const before = blocks().length;

      const paletteItem = PALETTE_ITEMS[0];
      const event = {
        previousContainer: { id: 'palette' },
        container: { id: 'tail' },
        item: { data: paletteItem },
      } as unknown as CdkDragDrop<unknown>;

      component['onTailDrop'](event);
      const list = blocks();
      expect(list.length).toBe(before + 1);
      expect(list[list.length - 1].type).toBe(paletteItem.blockType);
    });

    it('un drop interne (même conteneur) sur la queue est ignoré', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const before = blocks().length;
      const same = { id: 'tail' };
      component['onTailDrop']({ previousContainer: same, container: same, item: { data: {} } } as unknown as CdkDragDrop<unknown>);
      expect(blocks().length).toBe(before);
    });
  });

  // --- ngOnInit : garde « pas de module » ------------------------------------
  describe('création sans moduleId', () => {
    it('toaste une erreur et redirige vers le hub tutoriel', async () => {
      configure({});
      const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
      fixture.detectChanges();
      await fixture.whenStable();
      const toaster = TestBed.inject(ToastService);
      expect(toaster.error).toHaveBeenCalled();
      expect(navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
      expect(blocks().length).toBe(0);
    });

    it('moduleId non numérique est traité comme absent', async () => {
      configure({ moduleId: 'abc' });
      const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
      fixture.detectChanges();
      await fixture.whenStable();
      expect(navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
    });
  });

  // --- loadLesson : échec ----------------------------------------------------
  describe('chargement en édition : erreur', () => {
    beforeEach(() => configure({ slug: 'missing' }));

    it('toaste et redirige si getBySlug rejette', async () => {
      getBySlug.and.returnValue(throwError(() => ({ error: { message: 'boom' } })));
      const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
      fixture.detectChanges();
      await fixture.whenStable();
      const toaster = TestBed.inject(ToastService);
      expect(toaster.error).toHaveBeenCalledWith('boom');
      expect(navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
    });
  });

  // --- fillForm : repli bodyMarkdown / blocs vides ---------------------------
  describe('hydratation des blocs', () => {
    beforeEach(() => configure({ slug: 'first-plugin' }));

    it('réordonne les contentBlocks par `order`', async () => {
      await startEdit({
        contentBlocks: [
          { id: 2, order: 1, type: 'code', code: 'b' },
          { id: 1, order: 0, type: 'markdown', markdown: 'a' },
        ],
      } as Partial<LessonDetail>);
      expect(blocks()[0].type).toBe('markdown');
      expect(blocks()[1].type).toBe('code');
    });

    it('retombe sur bodyMarkdown si aucun contentBlock', async () => {
      await startEdit({ contentBlocks: [], bodyMarkdown: '# Legacy' } as Partial<LessonDetail>);
      expect(blocks().length).toBe(1);
      expect(blocks()[0].type).toBe('markdown');
      expect(blocks()[0].markdown.value).toBe('# Legacy');
    });

    it('seed un bloc markdown vide si aucune source', async () => {
      await startEdit({ contentBlocks: [], bodyMarkdown: undefined } as Partial<LessonDetail>);
      expect(blocks().length).toBe(1);
      expect(blocks()[0].type).toBe('markdown');
    });
  });

  // --- Palette : ajout de blocs / callouts -----------------------------------
  describe('insertion depuis la palette', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    it('onPaletteInsert (block) ajoute le bloc en fin de canvas', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const before = blocks().length;
      const blockItem = PALETTE_ITEMS.find((i) => i.kind === 'block')!;
      component['onPaletteInsert'](blockItem);
      expect(blocks().length).toBe(before + 1);
      expect(blocks().at(-1)!.type).toBe(blockItem.blockType);
    });

    it('onPaletteInsert (callout) ajoute un bloc callout pré-rempli', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const calloutItem = PALETTE_ITEMS.find((i) => i.kind === 'callout')!;
      component['onPaletteInsert'](calloutItem);
      const last = blocks().at(-1)!;
      expect(last.type).toBe('callout');
      expect(last.calloutVariant.value).toBe(calloutItem.variant!.id);
      // Heading/corps d'exemple résolus i18n (clés sans catalogue chargé).
      expect(last.heading.value).toBe(calloutItem.variant!.headingKey);
      expect(last.markdown.value).toBe(calloutItem.variant!.sampleKey);
    });

    it('addBlock (API publique) ajoute un bloc de base', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const before = blocks().length;
      component['addBlock']('code');
      expect(blocks().length).toBe(before + 1);
      expect(blocks().at(-1)!.type).toBe('code');
    });
  });

  // --- Réordonnancement : DnD canvas + boutons a11y --------------------------
  describe('réordonnancement', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    async function withThreeBlocks(): Promise<void> {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('code');
      component['addBlock']('video');
    }

    it('onCanvasDrop réordonne en interne et annonce la position', async () => {
      await withThreeBlocks();
      const firstUid = blocks()[0].uid;
      const canvas = { id: 'canvas' };
      component['onCanvasDrop']({
        previousContainer: canvas,
        container: canvas,
        previousIndex: 0,
        currentIndex: 2,
        item: { data: {} },
      } as unknown as Parameters<typeof component['onCanvasDrop']>[0]);
      expect(blocks()[2].uid).toBe(firstUid);
      expect(component['store'].liveAnnounce()).toContain('blockMoved');
    });

    it('onCanvasDrop sans déplacement (index identiques) ne fait rien', async () => {
      await withThreeBlocks();
      const canvas = { id: 'canvas' };
      const snapshot = blocks();
      component['onCanvasDrop']({
        previousContainer: canvas,
        container: canvas,
        previousIndex: 1,
        currentIndex: 1,
        item: { data: {} },
      } as unknown as Parameters<typeof component['onCanvasDrop']>[0]);
      expect(blocks()).toBe(snapshot);
    });

    it('onCanvasDrop depuis la palette insère à la position visée', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const item = PALETTE_ITEMS.find((i) => i.kind === 'block')!;
      component['onCanvasDrop']({
        previousContainer: { id: 'palette' },
        container: { id: 'canvas' },
        currentIndex: 0,
        item: { data: item },
      } as unknown as Parameters<typeof component['onCanvasDrop']>[0]);
      expect(blocks()[0].type).toBe(item.blockType);
    });

    it('moveUp / moveDown déplacent et bornent aux extrémités', async () => {
      await withThreeBlocks();
      component['store'].moveDown(0);
      expect(blocks()[1].type).toBe('markdown');
      component['store'].moveUp(1);
      expect(blocks()[0].type).toBe('markdown');
      // bornes : inertes
      const snap = blocks();
      component['store'].moveUp(0);
      component['store'].moveDown(snap.length - 1);
      expect(blocks()).toBe(snap);
    });
  });

  // --- Repli & suppression de blocs ------------------------------------------
  describe('repli / suppression', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    it('toggleCollapse plie puis déplie ; isCollapsed reflète', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const uid = blocks()[0].uid;
      expect(component['store'].isCollapsed(uid)).toBeFalse();
      component['store'].toggleCollapse(uid);
      expect(component['store'].isCollapsed(uid)).toBeTrue();
      component['store'].toggleCollapse(uid);
      expect(component['store'].isCollapsed(uid)).toBeFalse();
    });

    it('removeBlock retire le bloc, nettoie le repli et annonce', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('code');
      const uid = blocks()[0].uid;
      component['store'].toggleCollapse(uid);
      component['store'].removeBlock(uid);
      expect(blocks().some((b) => b.uid === uid)).toBeFalse();
      expect(component['store'].isCollapsed(uid)).toBeFalse();
      expect(component['store'].liveAnnounce()).toContain('blockDeleted');
    });
  });

  // --- blockLabel ------------------------------------------------------------
  describe('blockLabel', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    it('retourne titre vidéo / fileName / heading callout selon le type', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('video');
      component['addBlock']('code');
      component['addBlock']('markdown');
      const [, video, code, markdown] = blocks();
      video.videoTitle.setValue('My clip');
      code.fileName.setValue('Main.cs');
      expect(component['blockLabel'](video)).toBe('My clip');
      expect(component['blockLabel'](code)).toBe('Main.cs');
      expect(component['blockLabel'](markdown)).toBe('');
    });

    it('callout : heading si présent, sinon nom de variante, sinon vide', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const calloutItem = PALETTE_ITEMS.find((i) => i.kind === 'callout')!;
      component['onPaletteInsert'](calloutItem);
      const callout = blocks().at(-1)!;
      callout.heading.setValue('Custom heading');
      expect(component['blockLabel'](callout)).toBe('Custom heading');
      callout.heading.setValue('');
      expect(component['blockLabel'](callout)).toContain('.name');
      callout.calloutVariant.setValue('');
      expect(component['blockLabel'](callout)).toBe('');
    });
  });

  // --- Soumission : création / édition / erreurs -----------------------------
  describe('soumission', () => {
    function fillValid(): void {
      component['titleCtrl'].setValue('A valid lesson title');
      blocks()[0].markdown.setValue('Some body content');
    }

    it('création : POST create puis navigate vers la leçon', async () => {
      configure({ moduleId: '7' });
      fixture.detectChanges();
      await fixture.whenStable();
      const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
      fillValid();
      await component['submit']();
      expect(TestBed.inject(LessonService).create).toHaveBeenCalled();
      expect(navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial', 'lecon', 'slug']);
      expect(component['submitting']()).toBeFalse();
    });

    it('création : navigation de repli si pas de data', async () => {
      configure({ moduleId: '7' });
      (TestBed.inject(LessonService).create as jasmine.Spy).and.returnValue(of({ data: null }));
      fixture.detectChanges();
      await fixture.whenStable();
      const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
      fillValid();
      await component['submit']();
      expect(navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
    });

    it('submit invalide : toaste, marque les blocs touchés et n appelle pas le service', async () => {
      configure({ moduleId: '7' });
      fixture.detectChanges();
      await fixture.whenStable();
      // titre vide => form invalide
      await component['submit']();
      expect(TestBed.inject(LessonService).create).not.toHaveBeenCalled();
      expect(TestBed.inject(ToastService).error).toHaveBeenCalled();
      expect(blocks()[0].markdown.touched).toBeTrue();
    });

    it('submit ré-entrant ignoré quand submitting actif', async () => {
      configure({ moduleId: '7' });
      fixture.detectChanges();
      await fixture.whenStable();
      component['submitting'].set(true);
      await component['submit']();
      expect(TestBed.inject(LessonService).create).not.toHaveBeenCalled();
    });

    it('édition : PUT update puis navigate vers le slug', async () => {
      configure({ slug: 'first-plugin' });
      await startEdit();
      const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
      component['titleCtrl'].setValue('Edited valid title');
      await component['submit']();
      expect(update).toHaveBeenCalled();
      expect(navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial', 'lecon', 'first-plugin']);
    });

    it('soumission : erreur serveur => toast générique', async () => {
      configure({ moduleId: '7' });
      (TestBed.inject(LessonService).create as jasmine.Spy).and.returnValue(
        throwError(() => ({ error: { message: 'server-down' } })),
      );
      fixture.detectChanges();
      await fixture.whenStable();
      fillValid();
      await component['submit']();
      expect(TestBed.inject(ToastService).error).toHaveBeenCalledWith('server-down');
      expect(component['submitting']()).toBeFalse();
    });
  });

  // --- Suppression (admin) ---------------------------------------------------
  describe('suppression de leçon', () => {
    beforeEach(() => configure({ slug: 'first-plugin' }));

    it('refuse si non admin', async () => {
      await startEdit();
      await component['remove']();
      expect(TestBed.inject(LessonService).delete).not.toHaveBeenCalled();
    });

    it('admin : DELETE puis navigate vers le hub', async () => {
      isAdmin.set(true);
      await startEdit();
      const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
      await component['remove']();
      expect(TestBed.inject(LessonService).delete).toHaveBeenCalledWith(42);
      expect(navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial']);
    });

    it('admin : erreur de suppression => toast', async () => {
      isAdmin.set(true);
      (TestBed.inject(LessonService).delete as jasmine.Spy).and.returnValue(
        throwError(() => ({ error: { message: 'del-fail' } })),
      );
      await startEdit();
      await component['remove']();
      expect(TestBed.inject(ToastService).error).toHaveBeenCalledWith('del-fail');
      expect(component['submitting']()).toBeFalse();
    });
  });

  // --- Aperçu / divers -------------------------------------------------------
  describe('aperçu & helpers', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    it('togglePreview bascule showPreview', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      expect(component['showPreview']()).toBeFalse();
      component['togglePreview']();
      expect(component['showPreview']()).toBeTrue();
    });

    it('previewBlocks projette chaque bloc en ContentBlock', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('code');
      blocks().at(-1)!.code.setValue('x();');
      const preview = component['store'].previewBlocks();
      expect(preview.length).toBe(blocks().length);
      expect(preview.at(-1)!.type).toBe('code');
    });

    it('hasBlocks reflète la présence de blocs', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      expect(component['store'].hasBlocks()).toBeTrue();
    });

    it('trackBlock retourne l uid', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const b = blocks()[0];
      expect(component['trackBlock'](0, b)).toBe(b.uid);
    });

    it('videoPreview / calloutPreview projettent le bloc', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('video');
      const vb = blocks().at(-1)!;
      vb.videoUrl.setValue('https://youtu.be/dQw4w9WgXcQ');
      const cb = component['videoPreview'](vb);
      expect(cb.type).toBe('video');
      expect(cb.videoId).toBe('dQw4w9WgXcQ');

      const calloutBlock = blocks()[0];
      expect(component['calloutPreview'](calloutBlock).order).toBe(0);
    });
  });
});
