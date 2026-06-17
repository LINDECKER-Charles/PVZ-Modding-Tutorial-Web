import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';

import { ImageUploadComponent } from './image-upload';
import { ForumMediaUploadService, UploadEvent, UploadedImage } from '../../../services/request/forum/forum-media.service';
import { LessonService, MediaUploadEvent } from '../../../services/request/tutorial/lesson.service';
import { commonTestProviders } from '../../../../testing/test-setup';

function pngFile(name = 'a.png', type = 'image/png', size = 1000): File {
  const f = new File(['x'], name, { type });
  Object.defineProperty(f, 'size', { value: size });
  return f;
}

describe('ImageUploadComponent (logic)', () => {
  let forumMedia: jasmine.SpyObj<ForumMediaUploadService>;
  let lessonService: jasmine.SpyObj<LessonService>;
  let fixture: ComponentFixture<ImageUploadComponent>;
  let c: ImageUploadComponent;
  let uploadSubject: Subject<UploadEvent>;

  beforeEach(() => {
    uploadSubject = new Subject<UploadEvent>();
    forumMedia = jasmine.createSpyObj<ForumMediaUploadService>('ForumMediaUploadService', ['uploadImageWithProgress']);
    forumMedia.uploadImageWithProgress.and.returnValue(uploadSubject.asObservable());

    lessonService = jasmine.createSpyObj<LessonService>('LessonService', ['uploadMediaWithProgress']);
    lessonService.uploadMediaWithProgress.and.returnValue(
      of(
        { kind: 'progress', progress: 50 } as MediaUploadEvent,
        { kind: 'done', result: { url: 'tut-url', srcset: undefined, width: 1, height: 1 } } as MediaUploadEvent,
      ),
    );

    spyOn(URL, 'createObjectURL').and.returnValue('blob:fake');
    spyOn(URL, 'revokeObjectURL');

    TestBed.configureTestingModule({
      imports: [ImageUploadComponent],
      providers: [
        ...commonTestProviders(),
        { provide: ForumMediaUploadService, useValue: forumMedia },
        { provide: LessonService, useValue: lessonService },
      ],
    });
    fixture = TestBed.createComponent(ImageUploadComponent);
    c = fixture.componentInstance;
  });

  afterEach(() => TestBed.resetTestingModule());

  // ===== validation / sélection =====

  it('setFile rejette un type non autorisé', () => {
    c['setFile'](pngFile('a.txt', 'text/plain'));
    expect(c['error']()).toBe('shared.imageUpload.errorType');
    expect(c['file']()).toBeNull();
  });

  it('setFile rejette un fichier trop volumineux', () => {
    c['setFile'](pngFile('a.png', 'image/png', 9 * 1024 * 1024));
    expect(c['error']()).toBe('shared.imageUpload.errorSize');
  });

  it('setFile accepte un png valide et crée une preview', () => {
    c['setFile'](pngFile());
    expect(c['file']()).not.toBeNull();
    expect(c['previewUrl']()).toBe('blob:fake');
    expect(c['error']()).toBeNull();
  });

  it('onFileInput délègue à setFile et vide l input', () => {
    const input = { files: [pngFile()], value: 'x' } as unknown as HTMLInputElement;
    c['onFileInput']({ target: input } as unknown as Event);
    expect(c['file']()).not.toBeNull();
    expect(input.value).toBe('');
  });

  it('onDrop accepte un fichier déposé', () => {
    const ev = { preventDefault: () => {}, dataTransfer: { files: [pngFile()] } } as unknown as DragEvent;
    c['onDrop'](ev);
    expect(c['file']()).not.toBeNull();
    expect(c['dragging']()).toBeFalse();
  });

  it('onDragOver / onDragLeave pilotent dragging', () => {
    c['onDragOver']({ preventDefault: () => {} } as unknown as DragEvent);
    expect(c['dragging']()).toBeTrue();
    c['onDragLeave']({ preventDefault: () => {} } as unknown as DragEvent);
    expect(c['dragging']()).toBeFalse();
  });

  it('onAltInput met à jour alt', () => {
    c['onAltInput']({ target: { value: 'desc' } } as unknown as Event);
    expect(c['alt']()).toBe('desc');
  });

  // ===== canUpload =====

  it('canUpload exige fichier + alt + pas d upload en cours', () => {
    expect(c['canUpload']()).toBeFalse();
    c['setFile'](pngFile());
    expect(c['canUpload']()).toBeFalse(); // alt vide
    c['alt'].set('desc');
    expect(c['canUpload']()).toBeTrue();
    c['uploading'].set(true);
    expect(c['canUpload']()).toBeFalse();
  });

  // ===== clear =====

  it('clear réinitialise tout et révoque la preview', () => {
    c['setFile'](pngFile());
    c['alt'].set('desc');
    c['clear']();
    expect(c['file']()).toBeNull();
    expect(c['previewUrl']()).toBeNull();
    expect(c['alt']()).toBe('');
    expect(URL.revokeObjectURL).toHaveBeenCalled();
  });

  // ===== submit (forum) =====

  it('submit (forum) suit la progression puis émet uploaded', () => {
    let emitted: UploadedImage | undefined;
    c.uploaded.subscribe((e) => (emitted = e));
    c['setFile'](pngFile());
    c['alt'].set('desc');
    c['submit']();
    expect(forumMedia.uploadImageWithProgress).toHaveBeenCalled();

    uploadSubject.next({ kind: 'progress', progress: 50 });
    expect(c['progress']()).toBe(50);

    uploadSubject.next({ kind: 'done', result: { url: 'u', alt: 'server-alt' } as UploadedImage });
    expect(emitted?.url).toBe('u');
    expect(emitted?.alt).toBe('server-alt');
    expect(c['uploading']()).toBeFalse();
    expect(c['progress']()).toBe(100);
  });

  it('submit gère l erreur d upload', () => {
    c['setFile'](pngFile());
    c['alt'].set('desc');
    c['submit']();
    uploadSubject.error(new Error('x'));
    expect(c['uploading']()).toBeFalse();
    expect(c['error']()).toBe('shared.imageUpload.errorUpload');
  });

  it('submit no-op si canUpload faux', () => {
    c['submit']();
    expect(forumMedia.uploadImageWithProgress).not.toHaveBeenCalled();
  });

  it('resetAfterUpload vide la sélection après succès', () => {
    fixture.componentRef.setInput('resetAfterUpload', true);
    c['setFile'](pngFile());
    c['alt'].set('desc');
    c['submit']();
    uploadSubject.next({ kind: 'done', result: { url: 'u' } as UploadedImage });
    expect(c['file']()).toBeNull();
  });

  // ===== mode tutorial + uploadFn =====

  it('mode tutorial relaie progress + done depuis lessonService', () => {
    fixture.componentRef.setInput('mode', 'tutorial');
    let emitted: UploadedImage | undefined;
    c.uploaded.subscribe((e) => (emitted = e));
    c['setFile'](pngFile());
    c['alt'].set('desc');
    c['submit']();
    expect(lessonService.uploadMediaWithProgress).toHaveBeenCalled();
    expect(c['progress']()).toBe(100); // onSuccess finalise à 100 après le done
    expect(emitted?.url).toBe('tut-url');
    expect(emitted?.alt).toBe('desc');
  });

  it('uploadFn custom est prioritaire sur le mode', () => {
    const customFn = jasmine.createSpy('uploadFn').and.returnValue(of({ kind: 'done', result: { url: 'custom' } } as UploadEvent));
    fixture.componentRef.setInput('uploadFn', customFn);
    let emitted: UploadedImage | undefined;
    c.uploaded.subscribe((e) => (emitted = e));
    c['setFile'](pngFile());
    c['alt'].set('desc');
    c['submit']();
    expect(customFn).toHaveBeenCalled();
    expect(emitted?.url).toBe('custom');
    expect(forumMedia.uploadImageWithProgress).not.toHaveBeenCalled();
  });
});
