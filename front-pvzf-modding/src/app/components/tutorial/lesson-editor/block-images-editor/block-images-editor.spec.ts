import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { BlockImagesEditorComponent } from './block-images-editor';
import { LessonService, MediaUploadEvent } from '../../../../services/request/tutorial/lesson.service';
import { ToastService } from '../../../../services/toaster/toast.service';
import { ContentBlockType } from '../../../../models/tutorial/tutorial.model';
import { EditableBlock, GALLERY_MAX, makeBlock } from '../lesson-block-mapper';

describe('BlockImagesEditorComponent', () => {
  let fixture: ComponentFixture<BlockImagesEditorComponent>;
  let component: BlockImagesEditorComponent;
  let block: EditableBlock;

  function fileEvent(): Event {
    return { target: { files: [new File(['x'], 'a.png')], value: 'a.png' } } as unknown as Event;
  }

  /** Stream d'upload : une progression puis un `done` portant l'url/variantes. */
  function uploadStream(result: { url: string; srcset?: string; width?: number; height?: number }) {
    return of(
      { kind: 'progress', progress: 42 } as MediaUploadEvent,
      { kind: 'done', result } as MediaUploadEvent,
    );
  }

  async function create(type: ContentBlockType): Promise<void> {
    TestBed.configureTestingModule({
      imports: [BlockImagesEditorComponent, TranslateModule.forRoot()],
      providers: [
        provideZonelessChangeDetection(),
        {
          provide: LessonService,
          useValue: {
            uploadMediaWithProgress: jasmine
              .createSpy('uploadMediaWithProgress')
              .and.returnValue(uploadStream({ url: 'u' })),
          },
        },
        {
          provide: ToastService,
          useValue: { success: jasmine.createSpy('success'), error: jasmine.createSpy('error') },
        },
      ],
    });

    fixture = TestBed.createComponent(BlockImagesEditorComponent);
    component = fixture.componentInstance;
    block = makeBlock(type);
    fixture.componentRef.setInput('block', block);
    fixture.detectChanges();
    await fixture.whenStable();
  }

  // --- Lignes d'image (gallery) ----------------------------------------------

  describe('lignes d image (gallery)', () => {
    beforeEach(async () => create('gallery'));

    it('addImageRow ajoute jusqu à GALLERY_MAX, canAddImage borne', () => {
      while (component['canAddImage']()) component['addImageRow']();
      expect(block.images().length).toBe(GALLERY_MAX);
      const max = block.images().length;
      component['addImageRow'](); // no-op
      expect(block.images().length).toBe(max);
    });

    it('removeImageRow conserve au moins une ligne', () => {
      component['addImageRow']();
      const removeUid = block.images()[0].uid;
      component['removeImageRow'](removeUid);
      expect(block.images().length).toBe(1);
      // dernière ligne : non supprimable
      const lastUid = block.images()[0].uid;
      component['removeImageRow'](lastUid);
      expect(block.images().length).toBe(1);
    });

    it('moveImageUp / moveImageDown réordonnent et bornent', () => {
      component['addImageRow']();
      const [a, b] = block.images();
      component['moveImageDown'](0);
      expect(block.images()[1].uid).toBe(a.uid);
      component['moveImageUp'](1);
      expect(block.images()[0].uid).toBe(a.uid);
      const snap = block.images();
      component['moveImageUp'](0);
      component['moveImageDown'](snap.length - 1);
      expect(block.images()).toBe(snap);
      expect(b).toBeDefined();
    });

    it('trackImage retourne l uid de la ligne', () => {
      const row = block.images()[0];
      expect(component['trackImage'](0, row)).toBe(row.uid);
    });

    it('onImageFile upload : renseigne url + variantes, progression puis arrêt', () => {
      const row = block.images()[0];
      (TestBed.inject(LessonService).uploadMediaWithProgress as jasmine.Spy).and.returnValue(
        uploadStream({ url: 'http://x/y.webp', srcset: 'a 480w', width: 800, height: 600 }),
      );
      component['onImageFile'](row, fileEvent());
      expect(row.url.value).toBe('http://x/y.webp');
      expect(row.variants().srcset).toBe('a 480w');
      expect(row.progress()).toBe(42);
      expect(row.uploading()).toBeFalse();
    });

    it('onImageFile sans fichier est inerte', () => {
      const row = block.images()[0];
      component['onImageFile'](row, { target: { files: [], value: '' } } as unknown as Event);
      expect(row.url.value).toBe('');
      expect(TestBed.inject(LessonService).uploadMediaWithProgress).not.toHaveBeenCalled();
    });

    it('onImageFile toaste en cas d échec d upload', () => {
      const row = block.images()[0];
      (TestBed.inject(LessonService).uploadMediaWithProgress as jasmine.Spy).and.returnValue(
        throwError(() => ({ error: { message: 'up-fail' } })),
      );
      component['onImageFile'](row, fileEvent());
      expect(TestBed.inject(ToastService).error).toHaveBeenCalledWith('up-fail');
      expect(row.uploading()).toBeFalse();
    });

    it('imagePreview projette les champs trim/undefined', () => {
      const row = block.images()[0];
      row.url.setValue('  http://x  ');
      row.caption.setValue('');
      const preview = component['imagePreview'](row);
      expect(preview.url).toBe('http://x');
      expect(preview.caption).toBeUndefined();
    });
  });

  // --- Bloc image (ligne unique) -----------------------------------------------

  describe('bloc image (ligne unique)', () => {
    beforeEach(async () => create('image'));

    it('rend une seule ligne sans contrôles de réordonnancement', () => {
      expect(block.images().length).toBe(1);
      expect(fixture.nativeElement.querySelectorAll('.media-image-row').length).toBe(1);
      expect(fixture.nativeElement.querySelector('.media-row-controls')).toBeNull();
    });
  });

  // --- Bloc compare ----------------------------------------------------------

  describe('bloc compare', () => {
    beforeEach(async () => create('compare'));

    it('comparePreview null tant qu une url manque, sinon projette', () => {
      expect(component['comparePreview']()).toBeNull();
      block.beforeUrl.setValue('http://b');
      block.afterUrl.setValue('http://a');
      block.beforeLabel.setValue('Before');
      const preview = component['comparePreview']()!;
      expect(preview.beforeUrl).toBe('http://b');
      expect(preview.beforeLabel).toBe('Before');
    });

    it('onCompareFile upload le côté after : url + progression puis arrêt', () => {
      (TestBed.inject(LessonService).uploadMediaWithProgress as jasmine.Spy).and.returnValue(
        uploadStream({ url: 'http://a' }),
      );
      component['onCompareFile']('after', fileEvent());
      expect(block.afterUrl.value).toBe('http://a');
      expect(block.afterProgress()).toBe(42);
      expect(block.afterUploading()).toBeFalse();
    });

    it('onCompareFile toaste en cas d échec', () => {
      (TestBed.inject(LessonService).uploadMediaWithProgress as jasmine.Spy).and.returnValue(
        throwError(() => ({ error: { message: 'cmp-fail' } })),
      );
      component['onCompareFile']('before', fileEvent());
      expect(TestBed.inject(ToastService).error).toHaveBeenCalledWith('cmp-fail');
      expect(block.beforeUploading()).toBeFalse();
    });
  });
});
