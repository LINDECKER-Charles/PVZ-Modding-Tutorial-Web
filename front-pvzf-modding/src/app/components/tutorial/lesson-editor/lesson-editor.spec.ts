import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { of } from 'rxjs';

import { LessonEditorComponent } from './lesson-editor';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import { LessonDetail } from '../../../models/tutorial/tutorial.model';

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
      } as any;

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
      component['onTailDrop']({ previousContainer: same, container: same, item: { data: {} } } as any);
      expect(component['blocks']().length).toBe(before);
    });
  });
});
