import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { LessonEditorComponent } from './lesson-editor';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import { CdkDragDrop } from '@angular/cdk/drag-drop';
import { ContentBlockType, LessonDetail } from '../../../models/tutorial/tutorial.model';
import { UploadedImage } from '../../../services/request/forum/forum-media.service';

/**
 * Tests ciblant l'habillage #29 (hero/badge/SunPicker/barre sticky/tail) et le
 * sticky #15. La logique métier (mapping de blocs, validation, soumission) reste
 * couverte par le flux existant ; on vérifie ici les ponts ajoutés sans la régresser.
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
    translations: [],
    ...over,
  } as LessonDetail;
}

describe('LessonEditorComponent', () => {
  let fixture: ComponentFixture<LessonEditorComponent>;
  let component: LessonEditorComponent;

  let getBySlug: jasmine.Spy;
  let update: jasmine.Spy;
  let isAdmin: ReturnType<typeof signal<boolean>>;
  let snapshotParams: Record<string, string>;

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
            linkTranslation: jasmine.createSpy('linkTranslation').and.returnValue(of({})),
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
      expect(component['blocks']().length).toBe(1);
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
      const before = component['blocks']().length;

      const paletteItem = component['paletteGroups'][0].items[0];
      const event = {
        previousContainer: { id: 'palette' },
        container: { id: 'tail' },
        item: { data: paletteItem },
      } as unknown as CdkDragDrop<unknown>;

      component['onTailDrop'](event);
      const blocks = component['blocks']();
      expect(blocks.length).toBe(before + 1);
      expect(blocks[blocks.length - 1].type).toBe(paletteItem.blockType);
    });

    it('un drop interne (même conteneur) sur la queue est ignoré', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const before = component['blocks']().length;
      const same = { id: 'tail' };
      component['onTailDrop']({ previousContainer: same, container: same, item: { data: {} } } as unknown as CdkDragDrop<unknown>);
      expect(component['blocks']().length).toBe(before);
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
      expect(component['blocks']().length).toBe(0);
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
      const blocks = component['blocks']();
      expect(blocks[0].type).toBe('markdown');
      expect(blocks[1].type).toBe('code');
    });

    it('retombe sur bodyMarkdown si aucun contentBlock', async () => {
      await startEdit({ contentBlocks: [], bodyMarkdown: '# Legacy' } as Partial<LessonDetail>);
      const blocks = component['blocks']();
      expect(blocks.length).toBe(1);
      expect(blocks[0].type).toBe('markdown');
      expect(blocks[0].markdown.value).toBe('# Legacy');
    });

    it('seed un bloc markdown vide si aucune source', async () => {
      await startEdit({ contentBlocks: [], bodyMarkdown: undefined } as Partial<LessonDetail>);
      expect(component['blocks']().length).toBe(1);
      expect(component['blocks']()[0].type).toBe('markdown');
    });

    it('expose les traductions et calcule les langues manquantes', async () => {
      await startEdit({
        language: 'en',
        translations: [{ language: 'fr', slug: 'fr-slug' } as unknown as NonNullable<LessonDetail['translations']>[number]],
      });
      expect(component['translations']().length).toBe(1);
      const missing = component['missingLanguages']();
      expect(missing).not.toContain('en');
      expect(missing).not.toContain('fr');
    });
  });

  // --- Palette : ajout de blocs / callouts -----------------------------------
  describe('palette de création', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    it('insertPaletteItem (block) ajoute le bloc et referme le drawer', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['paletteDrawerOpen'].set(true);
      const before = component['blocks']().length;
      const blockItem = component['paletteGroups']
        .flatMap((g) => g.items)
        .find((i) => i.kind === 'block')!;
      component['insertPaletteItem'](blockItem);
      expect(component['blocks']().length).toBe(before + 1);
      expect(component['paletteDrawerOpen']()).toBeFalse();
    });

    it('insertPaletteItem (callout) ajoute un bloc callout pré-rempli', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const calloutItem = component['paletteGroups']
        .flatMap((g) => g.items)
        .find((i) => i.kind === 'callout')!;
      component['insertPaletteItem'](calloutItem);
      const last = component['blocks']().at(-1)!;
      expect(last.type).toBe('callout');
      expect(last.calloutVariant.value).toBe(calloutItem.variant!.id);
    });

    it('addBlock (API publique) ajoute un bloc de base', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const before = component['blocks']().length;
      component['addBlock']('code');
      expect(component['blocks']().length).toBe(before + 1);
      expect(component['blocks']().at(-1)!.type).toBe('code');
    });

    it('toggleFamily ouvre/ferme une famille ; isFamilyOpen reflète l état', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const fam = component['paletteGroups'][0].family;
      expect(component['isFamilyOpen'](fam)).toBeTrue(); // toutes ouvertes par défaut
      component['toggleFamily'](fam);
      expect(component['isFamilyOpen'](fam)).toBeFalse();
      component['toggleFamily'](fam);
      expect(component['isFamilyOpen'](fam)).toBeTrue();
    });

    it('togglePaletteDrawer bascule l état du drawer', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      expect(component['paletteDrawerOpen']()).toBeFalse();
      component['togglePaletteDrawer']();
      expect(component['paletteDrawerOpen']()).toBeTrue();
    });

    it('Echap referme le drawer palette ouvert (a11y)', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['paletteDrawerOpen'].set(true);
      component['onEscape']();
      expect(component['paletteDrawerOpen']()).toBeFalse();
    });

    it('Echap ne fait rien si le drawer est déjà fermé', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      expect(component['paletteDrawerOpen']()).toBeFalse();
      component['onEscape']();
      expect(component['paletteDrawerOpen']()).toBeFalse();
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
      const firstUid = component['blocks']()[0].uid;
      const canvas = { id: 'canvas' };
      component['onCanvasDrop']({
        previousContainer: canvas,
        container: canvas,
        previousIndex: 0,
        currentIndex: 2,
        item: { data: {} },
      } as unknown as Parameters<typeof component['onCanvasDrop']>[0]);
      expect(component['blocks']()[2].uid).toBe(firstUid);
      expect(component['liveAnnounce']()).toContain('blockMoved');
    });

    it('onCanvasDrop sans déplacement (index identiques) ne fait rien', async () => {
      await withThreeBlocks();
      const canvas = { id: 'canvas' };
      const snapshot = component['blocks']();
      component['onCanvasDrop']({
        previousContainer: canvas,
        container: canvas,
        previousIndex: 1,
        currentIndex: 1,
        item: { data: {} },
      } as unknown as Parameters<typeof component['onCanvasDrop']>[0]);
      expect(component['blocks']()).toBe(snapshot);
    });

    it('onCanvasDrop depuis la palette insère à la position visée', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const item = component['paletteGroups'].flatMap((g) => g.items).find((i) => i.kind === 'block')!;
      component['onCanvasDrop']({
        previousContainer: { id: 'palette' },
        container: { id: 'canvas' },
        currentIndex: 0,
        item: { data: item },
      } as unknown as Parameters<typeof component['onCanvasDrop']>[0]);
      expect(component['blocks']()[0].type).toBe(item.blockType);
    });

    it('moveUp / moveDown déplacent et bornent aux extrémités', async () => {
      await withThreeBlocks();
      component['moveDown'](0);
      expect(component['blocks']()[1].type).toBe('markdown');
      component['moveUp'](1);
      expect(component['blocks']()[0].type).toBe('markdown');
      // bornes : inertes
      const snap = component['blocks']();
      component['moveUp'](0);
      component['moveDown'](snap.length - 1);
      expect(component['blocks']()).toBe(snap);
    });
  });

  // --- Repli & suppression de blocs ------------------------------------------
  describe('repli / suppression', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    it('toggleBlockCollapse plie puis déplie ; isCollapsed reflète', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const uid = component['blocks']()[0].uid;
      expect(component['isCollapsed'](uid)).toBeFalse();
      component['toggleBlockCollapse'](uid);
      expect(component['isCollapsed'](uid)).toBeTrue();
      component['toggleBlockCollapse'](uid);
      expect(component['isCollapsed'](uid)).toBeFalse();
    });

    it('removeBlock retire le bloc, nettoie le repli et annonce', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('code');
      const uid = component['blocks']()[0].uid;
      component['toggleBlockCollapse'](uid);
      component['removeBlock'](uid);
      expect(component['blocks']().some((b) => b.uid === uid)).toBeFalse();
      expect(component['isCollapsed'](uid)).toBeFalse();
      expect(component['liveAnnounce']()).toContain('blockDeleted');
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
      const [, video, code, markdown] = component['blocks']();
      video.videoTitle.setValue('My clip');
      code.fileName.setValue('Main.cs');
      expect(component['blockLabel'](video)).toBe('My clip');
      expect(component['blockLabel'](code)).toBe('Main.cs');
      expect(component['blockLabel'](markdown)).toBe('');
    });

    it('callout : heading si présent, sinon nom de variante, sinon vide', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const calloutItem = component['paletteGroups'].flatMap((g) => g.items).find((i) => i.kind === 'callout')!;
      component['insertPaletteItem'](calloutItem);
      const callout = component['blocks']().at(-1)!;
      callout.heading.setValue('Custom heading');
      expect(component['blockLabel'](callout)).toBe('Custom heading');
      callout.heading.setValue('');
      expect(component['blockLabel'](callout)).toContain('.name');
      callout.calloutVariant.setValue('');
      expect(component['blockLabel'](callout)).toBe('');
    });
  });

  // --- Blocs média : lignes d'image -------------------------------------------
  describe('lignes d image (image / gallery)', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    async function galleryBlock() {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('gallery');
      return component['blocks']().at(-1)!;
    }

    it('addImageRow ajoute jusqu à GALLERY_MAX, canAddImage borne', async () => {
      const block = await galleryBlock();
      while (component['canAddImage'](block)) component['addImageRow'](block);
      expect(block.images().length).toBe(component['GALLERY_MAX']);
      const max = block.images().length;
      component['addImageRow'](block); // no-op
      expect(block.images().length).toBe(max);
    });

    it('removeImageRow conserve au moins une ligne', async () => {
      const block = await galleryBlock();
      component['addImageRow'](block);
      const removeUid = block.images()[0].uid;
      component['removeImageRow'](block, removeUid);
      expect(block.images().length).toBe(1);
      // dernière ligne : non supprimable
      const lastUid = block.images()[0].uid;
      component['removeImageRow'](block, lastUid);
      expect(block.images().length).toBe(1);
    });

    it('moveImageUp / moveImageDown réordonnent et bornent', async () => {
      const block = await galleryBlock();
      component['addImageRow'](block);
      const [a, b] = block.images();
      component['moveImageDown'](block, 0);
      expect(block.images()[1].uid).toBe(a.uid);
      component['moveImageUp'](block, 1);
      expect(block.images()[0].uid).toBe(a.uid);
      const snap = block.images();
      component['moveImageUp'](block, 0);
      component['moveImageDown'](block, snap.length - 1);
      expect(block.images()).toBe(snap);
      expect(b).toBeDefined();
    });

    it('trackImage retourne l uid de la ligne', async () => {
      const block = await galleryBlock();
      const row = block.images()[0];
      expect(component['trackImage'](0, row)).toBe(row.uid);
    });

    it('onImageUploaded renseigne url, alt (si vide) et variantes', async () => {
      const block = await galleryBlock();
      const row = block.images()[0];
      component['onImageUploaded'](row, {
        url: 'http://x/y.webp',
        alt: 'A duck',
        srcset: 'a 480w',
        width: 800,
        height: 600,
      } as unknown as UploadedImage);
      expect(row.url.value).toBe('http://x/y.webp');
      expect(row.alt.value).toBe('A duck');
      expect(row.variants().srcset).toBe('a 480w');
    });

    it('onImageUploaded ne réécrit pas un alt déjà saisi', async () => {
      const block = await galleryBlock();
      const row = block.images()[0];
      row.alt.setValue('Manual');
      component['onImageUploaded'](row, { url: 'u', alt: 'Auto' } as unknown as UploadedImage);
      expect(row.alt.value).toBe('Manual');
    });

    it('onImageFile upload puis renseigne l url', async () => {
      const block = await galleryBlock();
      const row = block.images()[0];
      const event = { target: { files: [new File(['x'], 'a.png')], value: 'a.png' } } as unknown as Event;
      await component['onImageFile'](block, row, event);
      expect(row.url.value).toBe('u');
      expect(row.uploading()).toBeFalse();
    });

    it('onImageFile sans fichier est inerte', async () => {
      const block = await galleryBlock();
      const row = block.images()[0];
      await component['onImageFile'](block, row, { target: { files: [], value: '' } } as unknown as Event);
      expect(row.url.value).toBe('');
    });

    it('onImageFile toaste en cas d échec d upload', async () => {
      const block = await galleryBlock();
      const row = block.images()[0];
      (TestBed.inject(LessonService).uploadMedia as jasmine.Spy).and.returnValue(
        throwError(() => ({ error: { message: 'up-fail' } })),
      );
      const event = { target: { files: [new File(['x'], 'a.png')], value: 'a.png' } } as unknown as Event;
      await component['onImageFile'](block, row, event);
      expect(TestBed.inject(ToastService).error).toHaveBeenCalledWith('up-fail');
      expect(row.uploading()).toBeFalse();
    });

    it('imagePreview projette les champs trim/undefined', async () => {
      const block = await galleryBlock();
      const row = block.images()[0];
      row.url.setValue('  http://x  ');
      row.caption.setValue('');
      const preview = component['imagePreview'](row);
      expect(preview.url).toBe('http://x');
      expect(preview.caption).toBeUndefined();
    });
  });

  // --- Bloc compare ----------------------------------------------------------
  describe('bloc compare', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    async function compareBlock() {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('compare');
      return component['blocks']().at(-1)!;
    }

    it('comparePreview null tant qu une url manque, sinon projette', async () => {
      const block = await compareBlock();
      expect(component['comparePreview'](block)).toBeNull();
      block.beforeUrl.setValue('http://b');
      block.afterUrl.setValue('http://a');
      block.beforeLabel.setValue('Before');
      const preview = component['comparePreview'](block)!;
      expect(preview.beforeUrl).toBe('http://b');
      expect(preview.beforeLabel).toBe('Before');
    });

    it('onCompareUploaded renseigne le côté visé', async () => {
      const block = await compareBlock();
      component['onCompareUploaded'](block, 'before', { url: 'http://b' } as unknown as UploadedImage);
      component['onCompareUploaded'](block, 'after', { url: 'http://a' } as unknown as UploadedImage);
      expect(block.beforeUrl.value).toBe('http://b');
      expect(block.afterUrl.value).toBe('http://a');
    });

    it('onCompareFile upload le côté after', async () => {
      const block = await compareBlock();
      const event = { target: { files: [new File(['x'], 'a.png')], value: 'a.png' } } as unknown as Event;
      await component['onCompareFile'](block, 'after', event);
      expect(block.afterUrl.value).toBe('u');
      expect(block.afterUploading()).toBeFalse();
    });

    it('onCompareFile toaste en cas d échec', async () => {
      const block = await compareBlock();
      (TestBed.inject(LessonService).uploadMedia as jasmine.Spy).and.returnValue(
        throwError(() => ({ error: { message: 'cmp-fail' } })),
      );
      const event = { target: { files: [new File(['x'], 'a.png')], value: 'a.png' } } as unknown as Event;
      await component['onCompareFile'](block, 'before', event);
      expect(TestBed.inject(ToastService).error).toHaveBeenCalledWith('cmp-fail');
    });
  });

  // --- Validation : blockHasError / isEmptyBlock -----------------------------
  describe('validation des blocs', () => {
    beforeEach(() => configure({ moduleId: '7' }));

    function add(type: ContentBlockType) {
      component['addBlock'](type);
      return component['blocks']().at(-1)!;
    }

    beforeEach(async () => {
      fixture.detectChanges();
      await fixture.whenStable();
    });

    it('markdown vide => erreur, rempli => valide', () => {
      const b = add('markdown');
      expect(component['blockHasError'](b)).toBeFalse(); // vide n est pas "invalid" mais "empty"
      b.markdown.setValue('a'.repeat(80_001));
      expect(component['blockHasError'](b)).toBeTrue();
    });

    it('video : titre requis + url invalide', () => {
      const b = add('video');
      expect(component['blockHasError'](b)).toBeTrue(); // pas de titre
      b.videoTitle.setValue('Clip');
      b.videoUrl.setValue('not-a-url');
      expect(component['blockHasError'](b)).toBeTrue(); // url non parsable
      b.videoUrl.setValue('https://youtu.be/dQw4w9WgXcQ');
      expect(component['blockHasError'](b)).toBeFalse();
    });

    it('callout : variante absente => erreur', () => {
      const b = add('callout');
      expect(component['blockHasError'](b)).toBeTrue();
      b.calloutVariant.setValue('tip');
      b.markdown.setValue('body');
      expect(component['blockHasError'](b)).toBeFalse();
    });

    it('image : première url requise', () => {
      const b = add('image');
      expect(component['blockHasError'](b)).toBeTrue();
      b.images()[0].url.setValue('http://x');
      expect(component['blockHasError'](b)).toBeFalse();
    });

    it('gallery : au moins une url remplie', () => {
      const b = add('gallery');
      expect(component['blockHasError'](b)).toBeTrue();
      b.images()[0].url.setValue('http://x');
      expect(component['blockHasError'](b)).toBeFalse();
    });

    it('compare : deux urls requises', () => {
      const b = add('compare');
      expect(component['blockHasError'](b)).toBeTrue();
      b.beforeUrl.setValue('http://b');
      b.afterUrl.setValue('http://a');
      expect(component['blockHasError'](b)).toBeFalse();
    });

    it('code : trop long => erreur', () => {
      const b = add('code');
      b.code.setValue('a'.repeat(40_001));
      expect(component['blockHasError'](b)).toBeTrue();
    });
  });

  // --- Soumission : création / édition / erreurs -----------------------------
  describe('soumission', () => {
    function fillValid(): void {
      component['titleCtrl'].setValue('A valid lesson title');
      component['blocks']()[0].markdown.setValue('Some body content');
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

    it('submit invalide : toaste et n appelle pas le service', async () => {
      configure({ moduleId: '7' });
      fixture.detectChanges();
      await fixture.whenStable();
      // titre vide => form invalide
      await component['submit']();
      expect(TestBed.inject(LessonService).create).not.toHaveBeenCalled();
      expect(TestBed.inject(ToastService).error).toHaveBeenCalled();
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

  // --- Traductions liées -----------------------------------------------------
  describe('traductions liées', () => {
    beforeEach(() => configure({ slug: 'first-plugin' }));

    it('linkTranslation : succès recharge la leçon et réinitialise', async () => {
      await startEdit();
      component['linkTargetSlug'].set('fr-variant');
      component['linkPanelOpen'].set(true);
      getBySlug.calls.reset();
      await component['linkTranslation']();
      expect(TestBed.inject(LessonService).linkTranslation).toHaveBeenCalledWith(42, 'fr-variant');
      expect(component['linkTargetSlug']()).toBe('');
      expect(component['linkPanelOpen']()).toBeFalse();
      expect(getBySlug).toHaveBeenCalled();
    });

    it('linkTranslation : cible vide => inerte', async () => {
      await startEdit();
      component['linkTargetSlug'].set('   ');
      await component['linkTranslation']();
      expect(TestBed.inject(LessonService).linkTranslation).not.toHaveBeenCalled();
    });

    it('linkTranslation : erreur => toast', async () => {
      (TestBed.inject(LessonService).linkTranslation as jasmine.Spy).and.returnValue(
        throwError(() => ({ error: { message: 'link-fail' } })),
      );
      await startEdit();
      component['linkTargetSlug'].set('fr-variant');
      await component['linkTranslation']();
      expect(TestBed.inject(ToastService).error).toHaveBeenCalledWith('link-fail');
      expect(component['linking']()).toBeFalse();
    });

    it('onLinkTargetInput met à jour le signal ; toggleLinkPanel bascule', async () => {
      await startEdit();
      component['onLinkTargetInput']({ target: { value: 'xy' } } as unknown as Event);
      expect(component['linkTargetSlug']()).toBe('xy');
      const open = component['linkPanelOpen']();
      component['toggleLinkPanel']();
      expect(component['linkPanelOpen']()).toBe(!open);
    });

    it('nativeName retombe sur le code si inconnu', async () => {
      await startEdit();
      expect(component['nativeName']('en')).toBeTruthy();
      expect(component['nativeName']('zz')).toBe('zz');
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
      component['blocks']().at(-1)!.code.setValue('x();');
      const preview = component['previewBlocks']();
      expect(preview.length).toBe(component['blocks']().length);
      expect(preview.at(-1)!.type).toBe('code');
    });

    it('hasBlocks reflète la présence de blocs', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      expect(component['hasBlocks']()).toBeTrue();
    });

    it('trackBlock retourne l uid', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      const b = component['blocks']()[0];
      expect(component['trackBlock'](0, b)).toBe(b.uid);
    });

    it('videoPreview / calloutPreview projettent le bloc', async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      component['addBlock']('video');
      const vb = component['blocks']().at(-1)!;
      vb.videoUrl.setValue('https://youtu.be/dQw4w9WgXcQ');
      const cb = component['videoPreview'](vb);
      expect(cb.type).toBe('video');
      expect(cb.videoId).toBe('dQw4w9WgXcQ');
    });
  });
});
