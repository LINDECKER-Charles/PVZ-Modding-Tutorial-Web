import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError, Subject } from 'rxjs';

import { ImageUploadComponent } from './image-upload';
import { ForumMediaUploadService, UploadEvent, UploadedImage } from '../../../services/request/forum/forum-media.service';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const m = (c: ImageUploadComponent) => c as any;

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

    lessonService = jasmine.createSpyObj<LessonService>('LessonService', ['uploadMedia']);
    lessonService.uploadMedia.and.returnValue(of({ url: 'tut-url', srcset: null, width: 1, height: 1 } as any));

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
    m(c).setFile(pngFile('a.txt', 'text/plain'));
    expect(m(c).error()).toBe('shared.imageUpload.errorType');
    expect(m(c).file()).toBeNull();
  });

  it('setFile rejette un fichier trop volumineux', () => {
    m(c).setFile(pngFile('a.png', 'image/png', 9 * 1024 * 1024));
    expect(m(c).error()).toBe('shared.imageUpload.errorSize');
  });

  it('setFile accepte un png valide et crée une preview', () => {
    m(c).setFile(pngFile());
    expect(m(c).file()).not.toBeNull();
    expect(m(c).previewUrl()).toBe('blob:fake');
    expect(m(c).error()).toBeNull();
  });

  it('onFileInput délègue à setFile et vide l input', () => {
    const input = { files: [pngFile()], value: 'x' } as any;
    m(c).onFileInput({ target: input });
    expect(m(c).file()).not.toBeNull();
    expect(input.value).toBe('');
  });

  it('onDrop accepte un fichier déposé', () => {
    const ev = { preventDefault: () => {}, dataTransfer: { files: [pngFile()] } } as any;
    m(c).onDrop(ev);
    expect(m(c).file()).not.toBeNull();
    expect(m(c).dragging()).toBeFalse();
  });

  it('onDragOver / onDragLeave pilotent dragging', () => {
    m(c).onDragOver({ preventDefault: () => {} } as any);
    expect(m(c).dragging()).toBeTrue();
    m(c).onDragLeave({ preventDefault: () => {} } as any);
    expect(m(c).dragging()).toBeFalse();
  });

  it('onAltInput met à jour alt', () => {
    m(c).onAltInput({ target: { value: 'desc' } });
    expect(m(c).alt()).toBe('desc');
  });

  // ===== canUpload =====

  it('canUpload exige fichier + alt + pas d upload en cours', () => {
    expect(m(c).canUpload()).toBeFalse();
    m(c).setFile(pngFile());
    expect(m(c).canUpload()).toBeFalse(); // alt vide
    m(c).alt.set('desc');
    expect(m(c).canUpload()).toBeTrue();
    m(c).uploading.set(true);
    expect(m(c).canUpload()).toBeFalse();
  });

  // ===== clear =====

  it('clear réinitialise tout et révoque la preview', () => {
    m(c).setFile(pngFile());
    m(c).alt.set('desc');
    m(c).clear();
    expect(m(c).file()).toBeNull();
    expect(m(c).previewUrl()).toBeNull();
    expect(m(c).alt()).toBe('');
    expect(URL.revokeObjectURL).toHaveBeenCalled();
  });

  // ===== submit (forum) =====

  it('submit (forum) suit la progression puis émet uploaded', () => {
    let emitted: UploadedImage | undefined;
    c.uploaded.subscribe((e) => (emitted = e));
    m(c).setFile(pngFile());
    m(c).alt.set('desc');
    m(c).submit();
    expect(forumMedia.uploadImageWithProgress).toHaveBeenCalled();

    uploadSubject.next({ kind: 'progress', progress: 50 });
    expect(m(c).progress()).toBe(50);

    uploadSubject.next({ kind: 'done', result: { url: 'u', alt: 'server-alt' } as any });
    expect(emitted?.url).toBe('u');
    expect(emitted?.alt).toBe('server-alt');
    expect(m(c).uploading()).toBeFalse();
    expect(m(c).progress()).toBe(100);
  });

  it('submit gère l erreur d upload', () => {
    m(c).setFile(pngFile());
    m(c).alt.set('desc');
    m(c).submit();
    uploadSubject.error(new Error('x'));
    expect(m(c).uploading()).toBeFalse();
    expect(m(c).error()).toBe('shared.imageUpload.errorUpload');
  });

  it('submit no-op si canUpload faux', () => {
    m(c).submit();
    expect(forumMedia.uploadImageWithProgress).not.toHaveBeenCalled();
  });

  it('resetAfterUpload vide la sélection après succès', () => {
    fixture.componentRef.setInput('resetAfterUpload', true);
    m(c).setFile(pngFile());
    m(c).alt.set('desc');
    m(c).submit();
    uploadSubject.next({ kind: 'done', result: { url: 'u' } as any });
    expect(m(c).file()).toBeNull();
  });

  // ===== mode tutorial + uploadFn =====

  it('mode tutorial synthétise un done depuis lessonService', () => {
    fixture.componentRef.setInput('mode', 'tutorial');
    let emitted: UploadedImage | undefined;
    c.uploaded.subscribe((e) => (emitted = e));
    m(c).setFile(pngFile());
    m(c).alt.set('desc');
    m(c).submit();
    expect(lessonService.uploadMedia).toHaveBeenCalled();
    expect(emitted?.url).toBe('tut-url');
  });

  it('uploadFn custom est prioritaire sur le mode', () => {
    const customFn = jasmine.createSpy('uploadFn').and.returnValue(of({ kind: 'done', result: { url: 'custom' } } as UploadEvent));
    fixture.componentRef.setInput('uploadFn', customFn);
    let emitted: UploadedImage | undefined;
    c.uploaded.subscribe((e) => (emitted = e));
    m(c).setFile(pngFile());
    m(c).alt.set('desc');
    m(c).submit();
    expect(customFn).toHaveBeenCalled();
    expect(emitted?.url).toBe('custom');
    expect(forumMedia.uploadImageWithProgress).not.toHaveBeenCalled();
  });
});
