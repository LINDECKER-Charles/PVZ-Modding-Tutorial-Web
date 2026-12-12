import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { of, throwError } from 'rxjs';

import { AdminStorageStats } from './storage-stats';
import { AdminRequest } from '../../../services/request/admin/admin-request';
import { StorageImageItem, StorageStats } from '../../../models/admin/storage-stats.model';
import { PagedResult } from '../../../models/interface/paged';
import { commonTestProviders } from '../../../../testing/test-setup';
import { pageHeadingIssues } from '../../../../testing/page-heading';

describe('AdminStorageStats (logic)', () => {
  let admin: jasmine.SpyObj<AdminRequest>;

  function build(browser = true): AdminStorageStats {
    admin = jasmine.createSpyObj<AdminRequest>('AdminRequest', [
      'getStorageStats', 'recalculateStorage', 'getStorageImages', 'getStorageFile',
    ]);
    admin.getStorageStats.and.returnValue(of({ totalBytes: 1000, folders: [] } as unknown as StorageStats));
    admin.recalculateStorage.and.returnValue(of({ totalBytes: 2000, folders: [] } as unknown as StorageStats));
    admin.getStorageImages.and.returnValue(of({
      items: [{ relativePath: 'avatars/a.webp', url: 'u', bytes: 1, lastModifiedUtc: '2026-01-01' }],
      total: 1,
    } as unknown as PagedResult<StorageImageItem>));
    admin.getStorageFile.and.returnValue(of(new Blob(['x'], { type: 'image/webp' })));

    TestBed.configureTestingModule({
      imports: [AdminStorageStats],
      providers: [
        ...commonTestProviders(),
        { provide: AdminRequest, useValue: admin },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
      ],
    });

    return TestBed.createComponent(AdminStorageStats).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('SSR : aucune requête', () => {
    const c = build(false);
    c.ngOnInit();
    expect(admin.getStorageStats).not.toHaveBeenCalled();
  });

  it('charge les stats au démarrage', () => {
    const c = build();
    c.ngOnInit();
    expect(c.stats()?.totalBytes).toBe(1000);
    expect(c.loading()).toBeFalse();
  });

  it('gère l erreur de chargement', () => {
    const c = build();
    admin.getStorageStats.and.returnValue(throwError(() => ({ error: { message: 'st-fail' } })));
    c.ngOnInit();
    expect(c.error()).toBe('st-fail');
  });

  it('recalculate met à jour les stats', () => {
    const c = build();
    c.recalculate();
    expect(c.stats()?.totalBytes).toBe(2000);
    expect(c.recalculating()).toBeFalse();
  });

  it('recalculate no-op si déjà en cours', () => {
    const c = build();
    c.recalculating.set(true);
    c.recalculate();
    expect(admin.recalculateStorage).not.toHaveBeenCalled();
  });

  it('percent calcule le ratio (0 si total nul)', () => {
    const c = build();
    c.stats.set({ totalBytes: 200, folders: [] } as unknown as StorageStats);
    expect(c.percent(50)).toBe(25);
    c.stats.set({ totalBytes: 0, folders: [] } as unknown as StorageStats);
    expect(c.percent(50)).toBe(0);
  });

  it('formatBytes formate en unités lisibles', () => {
    const c = build();
    expect(c.formatBytes(0)).toBe('0 o');
    expect(c.formatBytes(512)).toBe('512 o');
    expect(c.formatBytes(2048)).toBe('2.0 Ko');
    expect(c.formatBytes(5 * 1024 * 1024)).toBe('5.0 Mo');
  });

  // ===== images dossier =====

  it('toggleImages ouvre puis ferme le panneau images', () => {
    const c = build();
    c.toggleImages('avatars');
    expect(c.imagesFolder()).toBe('avatars');
    expect(admin.getStorageImages).toHaveBeenCalledWith('avatars', 1, 24);
    expect(c.images().length).toBe(1);
    c.toggleImages('avatars'); // re-toggle => ferme
    expect(c.imagesFolder()).toBeNull();
  });

  it('closeImages réinitialise', () => {
    const c = build();
    c.toggleImages('avatars');
    c.closeImages();
    expect(c.imagesFolder()).toBeNull();
    expect(c.images()).toEqual([]);
  });

  it('computeds pagination images', () => {
    const c = build();
    c.imagesTotal.set(50);
    c.imagesPage.set(2);
    expect(c.imagesTotalPages()).toBe(3); // pageSize 24
    expect(c.imagesRangeFrom()).toBe(25);
    expect(c.imagesRangeTo()).toBe(48);
    c.imagesTotal.set(0);
    expect(c.imagesRangeFrom()).toBe(0);
  });

  it('goToImagesPage borne et ignore la page courante', () => {
    const c = build();
    c.toggleImages('avatars');
    c.imagesTotal.set(100);
    admin.getStorageImages.calls.reset();
    c.goToImagesPage(1); // courante
    expect(admin.getStorageImages).not.toHaveBeenCalled();
    c.nextImages();
    expect(c.imagesPage()).toBe(2);
  });

  it('erreur de chargement des images', () => {
    const c = build();
    admin.getStorageImages.and.returnValue(throwError(() => ({ error: { message: 'img-fail' } })));
    c.toggleImages('avatars');
    expect(c.imagesError()).toBe('img-fail');
  });

  // ===== miniatures + lightbox (aperçu authentifié) =====

  it('charge les miniatures via l endpoint authentifié (blob → objectURL)', () => {
    const c = build();
    c.toggleImages('avatars');
    expect(admin.getStorageFile).toHaveBeenCalledWith('avatars/a.webp', true);
    expect(c.thumb('avatars/a.webp').status).toBe('ok');
    expect(c.thumb('avatars/a.webp').url).toMatch(/^blob:|^data:/);
  });

  it('miniature en erreur si le flux échoue', () => {
    const c = build();
    admin.getStorageFile.and.returnValue(throwError(() => new Error('boom')));
    c.toggleImages('avatars');
    expect(c.thumb('avatars/a.webp').status).toBe('error');
  });

  it('openLightbox no-op tant que la miniature n est pas prête', () => {
    const c = build();
    c.openLightbox('avatars/a.webp'); // aucune image chargée
    expect(c.lightboxOpen()).toBeFalse();
  });

  it('openLightbox ouvre l aperçu une fois la miniature chargée', () => {
    const c = build();
    c.toggleImages('avatars');
    c.openLightbox('avatars/a.webp');
    expect(c.lightboxOpen()).toBeTrue();
    expect(c.lightboxUrl()).toBe(c.thumb('avatars/a.webp').url ?? null);
    c.closeLightbox();
    expect(c.lightboxOpen()).toBeFalse();
  });

  it('closeImages ferme la lightbox et purge les miniatures', () => {
    const c = build();
    c.toggleImages('avatars');
    c.openLightbox('avatars/a.webp');
    c.closeImages();
    expect(c.lightboxOpen()).toBeFalse();
    expect(c.thumb('avatars/a.webp').status).toBe('loading'); // défaut après purge
  });

  it('rend un h1 unique, cible du aria-labelledby du main', () => {
    build();
    admin.getStorageStats.and.returnValue(of({
      totalBytes: 0, totalFiles: 0, folders: [], extensions: [], topFiles: [],
      computedAtUtc: '2026-01-01T00:00:00Z', fromCache: false,
    } as StorageStats));
    const fixture = TestBed.createComponent(AdminStorageStats);
    fixture.detectChanges();
    expect(pageHeadingIssues(fixture.nativeElement as HTMLElement)).toEqual([]);
  });
});
