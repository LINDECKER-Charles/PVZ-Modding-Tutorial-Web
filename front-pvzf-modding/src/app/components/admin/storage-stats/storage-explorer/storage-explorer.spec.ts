import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { of, throwError } from 'rxjs';

import { AdminStorageExplorer } from './storage-explorer';
import { AdminRequest } from '../../../../services/request/admin/admin-request';
import {
  StorageBrowseItem,
  StorageBrowseResponse,
} from '../../../../models/admin/storage-stats.model';
import { commonTestProviders } from '../../../../../testing/test-setup';

function dir(name: string, path = name): StorageBrowseItem {
  return { name, relativePath: path, isDir: true, bytes: 0, lastModifiedUtc: '2026-01-01T00:00:00Z', ext: null };
}

function file(name: string, ext: string, bytes: number, path = name): StorageBrowseItem {
  return { name, relativePath: path, isDir: false, bytes, lastModifiedUtc: '2026-01-01T00:00:00Z', ext };
}

function page(items: StorageBrowseItem[], currentPath = '', totalCount = items.length): StorageBrowseResponse {
  return {
    items,
    totalCount,
    currentPath,
    breadcrumbs: currentPath
      ? [{ name: 'wwwroot', path: '' }, { name: currentPath, path: currentPath }]
      : [{ name: 'wwwroot', path: '' }],
  };
}

describe('AdminStorageExplorer (logic)', () => {
  let admin: jasmine.SpyObj<AdminRequest>;

  const sample = page([dir('uploads'), file('readme.txt', 'txt', 100), file('logo.png', 'png', 2048)]);

  function build(browser = true): AdminStorageExplorer {
    admin = jasmine.createSpyObj<AdminRequest>('AdminRequest', [
      'getStorageBrowse', 'getStorageFile', 'downloadStorageFile',
    ]);
    admin.getStorageBrowse.and.returnValue(of(sample));
    admin.getStorageFile.and.returnValue(of(new Blob(['hello'], { type: 'text/plain' })));
    admin.downloadStorageFile.and.returnValue(of(void 0));

    TestBed.configureTestingModule({
      imports: [AdminStorageExplorer],
      providers: [
        ...commonTestProviders(),
        { provide: AdminRequest, useValue: admin },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
      ],
    });

    return TestBed.createComponent(AdminStorageExplorer).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('SSR : aucune requête au chargement', () => {
    const c = build(false);
    c.ngOnInit();
    expect(admin.getStorageBrowse).not.toHaveBeenCalled();
  });

  it('charge la racine au démarrage', () => {
    const c = build();
    c.ngOnInit();
    expect(admin.getStorageBrowse).toHaveBeenCalledWith('', 'name', false, 1, 50);
    expect(c.items().length).toBe(3);
    expect(c.totalCount()).toBe(3);
    expect(c.loading()).toBeFalse();
    expect(c.breadcrumbs().length).toBe(1);
  });

  it('entre dans un dossier (navigation)', () => {
    const c = build();
    c.ngOnInit();
    admin.getStorageBrowse.and.returnValue(of(page([file('a.txt', 'txt', 10)], 'uploads')));
    c.open(dir('uploads'));
    expect(admin.getStorageBrowse).toHaveBeenCalledWith('uploads', 'name', false, 1, 50);
    expect(c.currentPath()).toBe('uploads');
    expect(c.canGoUp).toBeTrue();
  });

  it('ignore l ouverture d un fichier', () => {
    const c = build();
    c.ngOnInit();
    admin.getStorageBrowse.calls.reset();
    c.open(file('logo.png', 'png', 1));
    expect(admin.getStorageBrowse).not.toHaveBeenCalled();
  });

  it('remonte via le fil d Ariane et le bouton parent', () => {
    const c = build();
    c.ngOnInit();
    c.currentPath.set('uploads');
    c.breadcrumbs.set([{ name: 'wwwroot', path: '' }, { name: 'uploads', path: 'uploads' }]);
    admin.getStorageBrowse.calls.reset();
    c.goUp();
    expect(c.currentPath()).toBe('');
    expect(admin.getStorageBrowse).toHaveBeenCalled();
  });

  it('tri : même colonne inverse desc, autre colonne réinitialise', () => {
    const c = build();
    c.ngOnInit();
    c.sort('size');
    expect(c.sortBy()).toBe('size');
    expect(c.desc()).toBeFalse();
    c.sort('size');
    expect(c.desc()).toBeTrue();
    c.sort('date');
    expect(c.sortBy()).toBe('date');
    expect(c.desc()).toBeFalse();
    expect(c.page()).toBe(1);
  });

  it('ariaSort reflète la colonne et la direction', () => {
    const c = build();
    expect(c.ariaSort('name')).toBe('ascending');
    c.sort('name');
    expect(c.ariaSort('name')).toBe('descending');
    expect(c.ariaSort('size')).toBe('none');
  });

  it('pagination déclenche un rechargement à la page demandée', () => {
    const c = build();
    c.ngOnInit();
    admin.getStorageBrowse.calls.reset();
    c.goToPage(2);
    expect(c.page()).toBe(2);
    expect(admin.getStorageBrowse).toHaveBeenCalledWith('', 'name', false, 2, 50);
    admin.getStorageBrowse.calls.reset();
    c.goToPage(2); // déjà courante
    expect(admin.getStorageBrowse).not.toHaveBeenCalled();
  });

  it('gère l erreur 400 (accès refusé) avec message back', () => {
    const c = build();
    admin.getStorageBrowse.and.returnValue(
      throwError(() => ({ status: 400, error: { detail: 'Chemin hors wwwroot' } })),
    );
    c.ngOnInit();
    expect(c.error()).toBe('Chemin hors wwwroot');
    expect(c.items()).toEqual([]);
  });

  it('gère une erreur générique avec repli i18n', () => {
    const c = build();
    admin.getStorageBrowse.and.returnValue(throwError(() => ({ status: 500, error: null })));
    c.ngOnInit();
    expect(c.error()).toBe('admin.storage.explorer.loadError');
  });

  it('canPreview : image oui, texte sous borne oui, texte au-dessus non', () => {
    const c = build();
    expect(c.canPreview(file('a.png', 'png', 9_000_000))).toBeTrue();
    expect(c.canPreview(file('a.txt', 'txt', 100))).toBeTrue();
    expect(c.canPreview(file('big.txt', 'txt', 600 * 1024))).toBeFalse();
    expect(c.canPreview(file('a.zip', 'zip', 10))).toBeFalse();
    expect(c.canPreview(dir('x'))).toBeFalse();
  });

  it('aperçu texte : remplit previewText depuis le blob', async () => {
    const c = build();
    c.preview(file('readme.txt', 'txt', 5));
    expect(admin.getStorageFile).toHaveBeenCalledWith('readme.txt', true);
    expect(c.previewKind()).toBe('text');
    await new Promise((resolve) => setTimeout(resolve, 50)); // Blob.text() résout via FileReader interne
    expect(c.previewText()).toBe('hello');
    expect(c.previewOpen()).toBeTrue();
    c.closePreview();
    expect(c.previewOpen()).toBeFalse();
  });

  it('aperçu image : crée un objectURL', () => {
    const c = build();
    admin.getStorageFile.and.returnValue(of(new Blob([new Uint8Array([1, 2])], { type: 'image/png' })));
    spyOn(URL, 'createObjectURL').and.returnValue('blob:fake');
    c.preview(file('logo.png', 'png', 2));
    expect(c.previewKind()).toBe('image');
    expect(c.previewImageUrl()).toBe('blob:fake');
  });

  it('téléchargement délègue au service (browser)', () => {
    const c = build();
    c.download(file('logo.png', 'png', 2));
    expect(admin.downloadStorageFile).toHaveBeenCalledWith('logo.png', 'logo.png');
  });

  it('typeLabel : dossier, extension, ou fichier', () => {
    const c = build();
    expect(c.typeLabel(dir('x'))).toBe('admin.storage.explorer.folder');
    expect(c.typeLabel(file('a.png', 'png', 1))).toBe('PNG');
    expect(c.typeLabel(file('noext', '', 1))).toBe('admin.storage.explorer.file');
  });

  it('formatBytes formate en unités lisibles', () => {
    const c = build();
    expect(c.formatBytes(0)).toBe('0 o');
    expect(c.formatBytes(2048)).toBe('2.0 Ko');
  });
});
