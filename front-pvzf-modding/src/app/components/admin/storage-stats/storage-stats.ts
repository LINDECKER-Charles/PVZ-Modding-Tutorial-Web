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
import { AdminRequest } from '../../../services/request/admin/admin-request';
import { StorageImageItem, StorageStats } from '../../../models/admin/storage-stats.model';
import { RevealDirective } from '../../../directives/reveal.directive';
import { AdminPanel } from '../admin-dashboard/components/admin-panel/admin-panel';
import { Donut } from '../charts/donut/donut';
import { PaginationComponent } from '../../shared/pagination/pagination';
import { AdminStorageExplorer } from './storage-explorer/storage-explorer';
import { ChartTone, DonutSlice } from '../charts/chart.types';

/** Onglets de la page Stockage : statistiques agrégées vs explorateur de fichiers. */
type StorageTab = 'stats' | 'explorer';

/**
 * État d'une miniature : récupérée via l'endpoint admin authentifié
 * (`GET /api/admin/storage/file?inline=true`) plutôt que par son URL publique,
 * qui n'est pas garantie servie en statique. Le blob alimente à la fois la
 * vignette et l'aperçu plein format (pas de second appel réseau).
 */
type ThumbState = { status: 'loading' | 'ok' | 'error'; url?: string };

/** Palette logique cyclique pour les parts du donut « par type de fichier ». */
const EXT_TONES: readonly ChartTone[] = ['accent', 'success', 'info', 'warning', 'danger', 'neutral'];

@Component({
  selector: 'app-admin-storage-stats',
  standalone: true,
  imports: [
    CommonModule,
    TranslateModule,
    RevealDirective,
    AdminPanel,
    Donut,
    PaginationComponent,
    AdminStorageExplorer,
  ],
  templateUrl: './storage-stats.html',
  styleUrl: './storage-stats.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminStorageStats implements OnInit, OnDestroy {
  /** Onglet courant : statistiques (défaut) ou explorateur de fichiers (feature 38). */
  public readonly tab = signal<StorageTab>('stats');

  public readonly stats = signal<StorageStats | null>(null);
  public readonly loading = signal(true);
  public readonly recalculating = signal(false);
  public readonly error = signal<string | null>(null);

  // ===== FIX-4 : visualisation des images d'un dossier =====
  /** Dossier dont les images sont affichées (null = panneau fermé). */
  public readonly imagesFolder = signal<string | null>(null);
  public readonly images = signal<StorageImageItem[]>([]);
  public readonly imagesTotal = signal(0);
  public readonly imagesPage = signal(1);
  public readonly imagesPageSize = 24;
  public readonly imagesLoading = signal(false);
  public readonly imagesError = signal<string | null>(null);

  public readonly imagesTotalPages = computed(() =>
    Math.max(1, Math.ceil(this.imagesTotal() / this.imagesPageSize)),
  );
  public readonly imagesRangeFrom = computed(() =>
    this.imagesTotal() === 0 ? 0 : (this.imagesPage() - 1) * this.imagesPageSize + 1,
  );
  public readonly imagesRangeTo = computed(() =>
    Math.min(this.imagesPage() * this.imagesPageSize, this.imagesTotal()),
  );

  /** Miniatures chargées (blob → objectURL), indexées par `relativePath`. */
  public readonly thumbs = signal<Record<string, ThumbState>>({});

  /** Image affichée en plein format dans la lightbox (`relativePath`), null = fermée. */
  public readonly lightboxPath = signal<string | null>(null);
  public readonly lightboxOpen = computed(() => this.lightboxPath() !== null);
  public readonly lightboxUrl = computed<string | null>(() => {
    const path = this.lightboxPath();
    return path ? (this.thumbs()[path]?.url ?? null) : null;
  });

  /** ObjectURLs des miniatures en cours, à révoquer pour éviter les fuites. */
  private readonly objectUrls = new Set<string>();

  /** Parts du donut « par type de fichier » : top extensions par octets, tons cycliques. */
  public readonly extensionSlices = computed<DonutSlice[]>(() => {
    const exts = this.stats()?.extensions ?? [];
    return exts.map((e, i) => ({
      label: (e.extension || this.translate.instant('admin.storage.noExtension')).toUpperCase(),
      value: e.bytes,
      tone: EXT_TONES[i % EXT_TONES.length],
    }));
  });

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  /** Ton de la part de donut correspondant à l'extension d'index `i` (pour la pastille de légende). */
  public extensionTone(i: number): ChartTone {
    return EXT_TONES[i % EXT_TONES.length];
  }

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.fetch();
  }

  public ngOnDestroy(): void {
    this.revokeThumbs();
  }

  public setTab(tab: StorageTab): void {
    this.tab.set(tab);
  }

  public recalculate(): void {
    if (this.recalculating()) return;
    this.recalculating.set(true);
    this.error.set(null);

    this.adminRequest
      .recalculateStorage()
      .pipe(
        finalize(() => this.recalculating.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (stats) => this.stats.set(stats),
        error: (err: HttpErrorResponse) => this.setError(err),
      });
  }

  /** Pourcentage d'une portion sur le total (0 si total nul), pour la barre de répartition. */
  public percent(bytes: number): number {
    const total = this.stats()?.totalBytes ?? 0;
    return total > 0 ? Math.round((bytes / total) * 1000) / 10 : 0;
  }

  /** Format humain Ko/Mo/Go (base 1024), arrondi à 1 décimale. */
  public formatBytes(bytes: number): string {
    if (bytes <= 0) return '0 o';
    const units = ['o', 'Ko', 'Mo', 'Go', 'To'];
    const i = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
    const value = bytes / Math.pow(1024, i);
    return `${i === 0 ? value : value.toFixed(1)} ${units[i]}`;
  }

  // ===== FIX-4 : navigation des images d'un dossier =====

  /** Bascule l'affichage des images d'un dossier (toggle ouvert/fermé). */
  public toggleImages(folder: string): void {
    if (this.imagesFolder() === folder) {
      this.closeImages();
      return;
    }
    this.imagesFolder.set(folder);
    this.images.set([]);
    this.imagesTotal.set(0);
    this.imagesError.set(null);
    this.loadImages(1);
  }

  public closeImages(): void {
    this.imagesFolder.set(null);
    this.images.set([]);
    this.imagesTotal.set(0);
    this.imagesError.set(null);
    this.closeLightbox();
    this.revokeThumbs();
    this.thumbs.set({});
  }

  // ===== Miniatures + lightbox (aperçu authentifié, cf. explorateur) =====

  /** État de la miniature d'une image (par défaut : en chargement). */
  public thumb(relativePath: string): ThumbState {
    return this.thumbs()[relativePath] ?? { status: 'loading' };
  }

  /** Ouvre l'aperçu plein format ; no-op tant que la miniature n'est pas prête. */
  public openLightbox(relativePath: string): void {
    if (this.thumb(relativePath).status !== 'ok') return;
    this.lightboxPath.set(relativePath);
  }

  public closeLightbox(): void {
    this.lightboxPath.set(null);
  }

  public goToImagesPage(target: number): void {
    const bounded = Math.min(Math.max(1, target), this.imagesTotalPages());
    if (bounded === this.imagesPage()) return;
    this.loadImages(bounded);
  }
  public previousImages(): void { this.goToImagesPage(this.imagesPage() - 1); }
  public nextImages(): void { this.goToImagesPage(this.imagesPage() + 1); }

  private loadImages(page: number): void {
    const folder = this.imagesFolder();
    if (folder == null) return;
    this.closeLightbox();
    this.imagesLoading.set(true);
    this.imagesError.set(null);
    this.imagesPage.set(page);

    this.adminRequest
      .getStorageImages(folder, page, this.imagesPageSize)
      .pipe(
        finalize(() => this.imagesLoading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (res) => {
          this.images.set(res.items);
          this.imagesTotal.set(res.total);
          this.loadThumbnails(res.items);
        },
        error: (err: HttpErrorResponse) => {
          const payload = err.error as { message?: string } | null;
          this.imagesError.set(payload?.message ?? this.translate.instant('admin.storage.images.loadError'));
        },
      });
  }

  /**
   * Charge chaque miniature via l'endpoint admin authentifié (blob → objectURL),
   * en remplacement de l'URL publique non garantie servie en statique. Le blob
   * sert aussi de source à la lightbox (pas de second appel réseau).
   */
  private loadThumbnails(items: StorageImageItem[]): void {
    this.revokeThumbs();
    this.thumbs.set(
      Object.fromEntries(items.map((it) => [it.relativePath, { status: 'loading' } as ThumbState])),
    );

    for (const it of items) {
      this.adminRequest
        .getStorageFile(it.relativePath, true)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (blob) => {
            const url = URL.createObjectURL(blob);
            this.objectUrls.add(url);
            this.thumbs.update((m) => ({ ...m, [it.relativePath]: { status: 'ok', url } }));
          },
          error: () =>
            this.thumbs.update((m) => ({ ...m, [it.relativePath]: { status: 'error' } })),
        });
    }
  }

  private revokeThumbs(): void {
    for (const url of this.objectUrls) URL.revokeObjectURL(url);
    this.objectUrls.clear();
  }

  private fetch(): void {
    this.loading.set(true);
    this.error.set(null);

    this.adminRequest
      .getStorageStats()
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (stats) => this.stats.set(stats),
        error: (err: HttpErrorResponse) => this.setError(err),
      });
  }

  private setError(err: HttpErrorResponse): void {
    const payload = err.error as { message?: string } | null;
    this.error.set(payload?.message ?? this.translate.instant('admin.storage.loadError'));
  }
}
