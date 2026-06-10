import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  OnDestroy,
  OnInit,
  PLATFORM_ID,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs/operators';
import { AdminRequest } from '../../../../services/request/admin/admin-request';
import {
  StorageBreadcrumb,
  StorageBrowseItem,
} from '../../../../models/admin/storage-stats.model';
import { AdminPanel } from '../../admin-dashboard/components/admin-panel/admin-panel';
import { PaginationComponent } from '../../../shared/pagination/pagination';
import { EmptyStateComponent } from '../../../shared/empty-state/empty-state';
import { ErrorStateComponent } from '../../../shared/error-state/error-state';

/** Critère de tri des colonnes triables de l'explorateur. */
type SortBy = 'name' | 'size' | 'date';

/** Type d'aperçu courant dans le panneau latéral. */
type PreviewKind = 'image' | 'text';

/** Extensions (sans point) éligibles à l'aperçu texte inline. */
const TEXT_EXTS: ReadonlySet<string> = new Set([
  'txt', 'json', 'jsonl', 'md', 'xml', 'csv', 'log', 'yml', 'yaml', 'svg', 'html', 'css', 'js', 'ts',
]);

/** Extensions image éligibles à l'aperçu inline. */
const IMAGE_EXTS: ReadonlySet<string> = new Set([
  'png', 'jpg', 'jpeg', 'gif', 'webp', 'avif', 'bmp', 'ico',
]);

/** Borne d'aperçu texte (alignée sur le back) : 512 KiB. */
const TEXT_PREVIEW_MAX = 512 * 1024;

/**
 * Explorateur de l'arborescence `wwwroot` (feature 38) : navigation par dossiers
 * (fil d'Ariane, entrer/remonter), table triable des fichiers, aperçu inline
 * (image / texte ≤ 512 KiB) et téléchargement en streaming. Signal-first / OnPush,
 * SSR-safe (aucun appel HTTP côté serveur), sans émoji.
 */
@Component({
  selector: 'app-admin-storage-explorer',
  standalone: true,
  imports: [
    CommonModule,
    TranslateModule,
    AdminPanel,
    PaginationComponent,
    EmptyStateComponent,
    ErrorStateComponent,
  ],
  templateUrl: './storage-explorer.html',
  styleUrl: './storage-explorer.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminStorageExplorer implements OnInit, OnDestroy {
  public readonly items = signal<StorageBrowseItem[]>([]);
  public readonly totalCount = signal(0);
  public readonly currentPath = signal('');
  public readonly breadcrumbs = signal<StorageBreadcrumb[]>([]);
  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);

  public readonly sortBy = signal<SortBy>('name');
  public readonly desc = signal(false);
  public readonly page = signal(1);
  public readonly pageSize = 50;

  // ===== Aperçu (image / texte) =====
  public readonly previewName = signal<string | null>(null);
  public readonly previewKind = signal<PreviewKind | null>(null);
  public readonly previewImageUrl = signal<string | null>(null);
  public readonly previewText = signal<string | null>(null);
  public readonly previewLoading = signal(false);
  public readonly previewError = signal<string | null>(null);
  public readonly previewOpen = computed(() => this.previewName() !== null);

  /** Vrai si la page courante est vide (mais le répertoire/parcours n'a pas échoué). */
  public readonly isEmpty = computed(
    () => !this.loading() && !this.error() && this.items().length === 0,
  );

  /** ObjectURL d'aperçu image en cours, à révoquer pour éviter les fuites. */
  private currentObjectUrl: string | null = null;

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.fetch();
  }

  public ngOnDestroy(): void {
    this.revokeObjectUrl();
  }

  // ===== Navigation =====

  /** Entre dans un dossier (clic sur une ligne `isDir`). */
  public open(item: StorageBrowseItem): void {
    if (!item.isDir) return;
    this.setPath(item.relativePath);
  }

  /** Navigue vers un segment du fil d'Ariane (racine = path ""). */
  public goCrumb(crumb: StorageBreadcrumb): void {
    this.setPath(crumb.path);
  }

  /** Remonte d'un niveau (avant-dernier segment du fil d'Ariane), no-op à la racine. */
  public goUp(): void {
    const crumbs = this.breadcrumbs();
    if (crumbs.length < 2) return;
    this.setPath(crumbs[crumbs.length - 2].path);
  }

  public get canGoUp(): boolean {
    return this.currentPath() !== '';
  }

  private setPath(path: string): void {
    if (path === this.currentPath()) return;
    this.closePreview();
    this.currentPath.set(path);
    this.page.set(1);
    this.fetch();
  }

  // ===== Tri =====

  /** Bascule le tri : même colonne → inverse `desc` ; sinon nouvelle colonne ascendante. */
  public sort(col: SortBy): void {
    if (this.sortBy() === col) {
      this.desc.update((d) => !d);
    } else {
      this.sortBy.set(col);
      this.desc.set(false);
    }
    this.page.set(1);
    this.fetch();
  }

  /** Indicateur de direction pour l'aria-sort de l'en-tête (`ascending`/`descending`/`none`). */
  public ariaSort(col: SortBy): 'ascending' | 'descending' | 'none' {
    if (this.sortBy() !== col) return 'none';
    return this.desc() ? 'descending' : 'ascending';
  }

  // ===== Pagination =====

  public goToPage(target: number): void {
    if (target === this.page()) return;
    this.page.set(target);
    this.fetch();
  }

  // ===== Aperçu / téléchargement =====

  /** Vrai si l'entrée peut être consultée inline (image ; ou texte ≤ borne). */
  public canPreview(item: StorageBrowseItem): boolean {
    if (item.isDir) return false;
    const ext = this.extOf(item);
    if (IMAGE_EXTS.has(ext)) return true;
    return TEXT_EXTS.has(ext) && item.bytes <= TEXT_PREVIEW_MAX;
  }

  /** Consulter : récupère le flux inline et l'affiche (image dans <img>, texte dans <pre>). */
  public preview(item: StorageBrowseItem): void {
    if (!isPlatformBrowser(this.platformId) || !this.canPreview(item)) return;

    const ext = this.extOf(item);
    const kind: PreviewKind = IMAGE_EXTS.has(ext) ? 'image' : 'text';

    this.closePreview();
    this.previewName.set(item.name);
    this.previewKind.set(kind);
    this.previewLoading.set(true);
    this.previewError.set(null);

    this.adminRequest
      .getStorageFile(item.relativePath, true)
      .pipe(
        finalize(() => this.previewLoading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (blob) => this.renderPreview(blob, kind),
        error: (err: HttpErrorResponse) =>
          this.previewError.set(this.messageFrom(err, 'admin.storage.explorer.loadError')),
      });
  }

  /** Télécharge le fichier (streaming, browser only). */
  public download(item: StorageBrowseItem): void {
    if (item.isDir) return;
    this.adminRequest
      .downloadStorageFile(item.relativePath, item.name)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        error: (err: HttpErrorResponse) =>
          this.error.set(this.messageFrom(err, 'admin.storage.explorer.loadError')),
      });
  }

  public closePreview(): void {
    this.revokeObjectUrl();
    this.previewName.set(null);
    this.previewKind.set(null);
    this.previewImageUrl.set(null);
    this.previewText.set(null);
    this.previewError.set(null);
    this.previewLoading.set(false);
  }

  // ===== Format =====

  /** Format humain Ko/Mo/Go (base 1024), arrondi à 1 décimale. */
  public formatBytes(bytes: number): string {
    if (bytes <= 0) return '0 o';
    const units = ['o', 'Ko', 'Mo', 'Go', 'To'];
    const i = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
    const value = bytes / Math.pow(1024, i);
    return `${i === 0 ? value : value.toFixed(1)} ${units[i]}`;
  }

  /** Libellé de type lisible : extension en MAJ (sans point) ou « dossier ». */
  public typeLabel(item: StorageBrowseItem): string {
    if (item.isDir) return this.translate.instant('admin.storage.explorer.folder');
    const ext = this.extOf(item);
    return ext ? ext.toUpperCase() : this.translate.instant('admin.storage.explorer.file');
  }

  public retry(): void {
    this.fetch();
  }

  // ===== Internes =====

  private extOf(item: StorageBrowseItem): string {
    return (item.ext ?? '').replace(/^\./, '').toLowerCase();
  }

  private renderPreview(blob: Blob, kind: PreviewKind): void {
    if (kind === 'image') {
      const url = URL.createObjectURL(blob);
      this.currentObjectUrl = url;
      this.previewImageUrl.set(url);
      return;
    }
    blob
      .text()
      .then((text) => this.previewText.set(text))
      .catch(() =>
        this.previewError.set(this.translate.instant('admin.storage.explorer.loadError')),
      );
  }

  private revokeObjectUrl(): void {
    if (this.currentObjectUrl) {
      URL.revokeObjectURL(this.currentObjectUrl);
      this.currentObjectUrl = null;
    }
  }

  private fetch(): void {
    this.loading.set(true);
    this.error.set(null);

    this.adminRequest
      .getStorageBrowse(this.currentPath(), this.sortBy(), this.desc(), this.page(), this.pageSize)
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (res) => {
          this.items.set(res.items);
          this.totalCount.set(res.totalCount);
          this.currentPath.set(res.currentPath);
          this.breadcrumbs.set(res.breadcrumbs);
        },
        error: (err: HttpErrorResponse) => {
          // 400 = path-traversal / dossier inexistant → message d'accès refusé clair.
          const fallback =
            err.status === 400
              ? 'admin.storage.explorer.accessDenied'
              : 'admin.storage.explorer.loadError';
          this.error.set(this.messageFrom(err, fallback));
          this.items.set([]);
          this.totalCount.set(0);
        },
      });
  }

  /** Détail ProblemDetails (title/detail FR du back) sinon repli i18n. */
  private messageFrom(err: HttpErrorResponse, fallbackKey: string): string {
    const payload = err.error as { detail?: string; title?: string; message?: string } | null;
    return (
      payload?.detail ??
      payload?.title ??
      payload?.message ??
      this.translate.instant(fallbackKey)
    );
  }
}
