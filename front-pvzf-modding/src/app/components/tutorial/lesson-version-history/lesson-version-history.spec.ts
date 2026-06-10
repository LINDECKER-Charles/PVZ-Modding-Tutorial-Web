import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { LessonVersionHistoryComponent } from './lesson-version-history';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { LessonVersionDetail, LessonVersionSummary, ServiceResult, UserPreview } from '../../../models/tutorial/tutorial.model';
import { ToastService } from '../../../services/toaster/toast.service';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('LessonVersionHistoryComponent (logic)', () => {
  let lessonService: jasmine.SpyObj<LessonService>;
  let toaster: jasmine.SpyObj<ToastService>;

  function build(): LessonVersionHistoryComponent {
    lessonService = jasmine.createSpyObj<LessonService>('LessonService', ['getVersions', 'getVersion', 'restoreVersion']);
    lessonService.getVersions.and.returnValue(of([{ versionNumber: 1 }, { versionNumber: 2 }] as unknown as LessonVersionSummary[]));
    lessonService.getVersion.and.returnValue(of({ versionNumber: 1, contentBlocks: [] } as unknown as LessonVersionDetail));
    lessonService.restoreVersion.and.returnValue(of({} as ServiceResult));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);

    TestBed.configureTestingModule({
      imports: [LessonVersionHistoryComponent],
      providers: [
        ...commonTestProviders(),
        { provide: LessonService, useValue: lessonService },
        { provide: ToastService, useValue: toaster },
      ],
    });

    const c = TestBed.createComponent(LessonVersionHistoryComponent).componentInstance;
    c.lessonId = 7;
    return c;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('openDialog charge les versions et marque ouvert', async () => {
    const c = build();
    await c['openDialog']({ target: document.createElement('button') } as unknown as MouseEvent);
    expect(c['open']()).toBeTrue();
    expect(lessonService.getVersions).toHaveBeenCalledWith(7);
    expect(c['versions']().length).toBe(2);
    expect(c['hasVersions']()).toBeTrue();
  });

  it('loadVersions remonte l erreur', async () => {
    const c = build();
    lessonService.getVersions.and.returnValue(throwError(() => ({ error: { message: 'v-fail' } })));
    await c['openDialog']({ target: document.createElement('button') } as unknown as MouseEvent);
    expect(toaster.error).toHaveBeenCalledWith('v-fail');
  });

  it('close réinitialise et refocalise le déclencheur', async () => {
    const c = build();
    const trigger = document.createElement('button');
    spyOn(trigger, 'focus');
    await c['openDialog']({ target: trigger } as unknown as MouseEvent);
    c['close']();
    expect(c['open']()).toBeFalse();
    expect(c['selected']()).toBeNull();
    expect(trigger.focus).toHaveBeenCalled();
  });

  it('onBackdrop ferme seulement si clic sur le fond', () => {
    const c = build();
    c['open'].set(true);
    const node = document.createElement('div');
    c['onBackdrop']({ target: node, currentTarget: node } as unknown as MouseEvent);
    expect(c['open']()).toBeFalse();

    c['open'].set(true);
    c['onBackdrop']({ target: document.createElement('span'), currentTarget: node } as unknown as MouseEvent);
    expect(c['open']()).toBeTrue();
  });

  it('onKeydown Escape ferme', () => {
    const c = build();
    c['open'].set(true);
    const ev = new KeyboardEvent('keydown', { key: 'Escape' });
    spyOn(ev, 'stopPropagation');
    c['onKeydown'](ev);
    expect(c['open']()).toBeFalse();
    expect(ev.stopPropagation).toHaveBeenCalled();
  });

  it('view charge le détail d une version', async () => {
    const c = build();
    await c['view'](1);
    expect(lessonService.getVersion).toHaveBeenCalledWith(7, 1);
    expect(c['selected']()?.versionNumber).toBe(1);
  });

  it('view remonte l erreur', async () => {
    const c = build();
    lessonService.getVersion.and.returnValue(throwError(() => ({ error: { message: 'view-fail' } })));
    await c['view'](1);
    expect(toaster.error).toHaveBeenCalledWith('view-fail');
  });

  it('backToList efface la sélection', () => {
    const c = build();
    c['selected'].set({ versionNumber: 1 } as unknown as LessonVersionDetail);
    c['backToList']();
    expect(c['selected']()).toBeNull();
  });

  it('restore confirme, restaure, ferme et émet restored', async () => {
    const c = build();
    spyOn(window, 'confirm').and.returnValue(true);
    const restored = jasmine.createSpy('restored');
    c.restored.subscribe(restored);
    await c['restore'](2);
    expect(lessonService.restoreVersion).toHaveBeenCalledWith(7, 2);
    expect(toaster.success).toHaveBeenCalled();
    expect(c['open']()).toBeFalse();
    expect(restored).toHaveBeenCalled();
  });

  it('restore annulé par confirm ne restaure pas', async () => {
    const c = build();
    spyOn(window, 'confirm').and.returnValue(false);
    await c['restore'](2);
    expect(lessonService.restoreVersion).not.toHaveBeenCalled();
  });

  it('restore remonte l erreur', async () => {
    const c = build();
    spyOn(window, 'confirm').and.returnValue(true);
    lessonService.restoreVersion.and.returnValue(throwError(() => ({ error: { message: 'r-fail' } })));
    await c['restore'](2);
    expect(toaster.error).toHaveBeenCalledWith('r-fail');
    expect(c['restoring']()).toBeFalse();
  });

  it('editorName retombe sur slug puis libellé inconnu', () => {
    const c = build();
    expect(c['editorName'](null)).toBe('tutorial.versions.unknownEditor');
    expect(c['editorName']({ username: ' ', slug: 's' } as unknown as UserPreview)).toBe('s');
    expect(c['editorName']({ username: 'U', slug: 's' } as unknown as UserPreview)).toBe('U');
  });

  it('difficultyOf borne 1..3, null si absent', () => {
    const c = build();
    expect(c['difficultyOf'](null)).toBeNull();
    expect(c['difficultyOf'](5)).toBe(3);
    expect(c['difficultyOf'](0)).toBe(1);
    expect(c['difficultyOf'](2)).toBe(2);
  });
});
