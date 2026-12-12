import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  PLATFORM_ID,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs/operators';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { ContactService } from '../../../services/request/support/contact.service';
import { ToastService } from '../../../services/toaster/toast.service';
import {
  ContactRequestItem,
  ContactRequestStatus,
  ContactRequestType,
} from '../../../models/support/contact.model';
import { PaginationComponent } from '../../shared/pagination/pagination';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { SelectComponent } from '../../shared/select/select.component';
import { keyedOptions } from '../../shared/select/select-options';

/** Valeur de filtre : un type/statut précis ou `'all'` (pas de filtre serveur). */
type TypeFilter = ContactRequestType | 'all';
type StatusFilter = ContactRequestStatus | 'all';

/**
 * Page `/admin/contact` (ADMIN+) : demandes du formulaire de contact (feature 21).
 * Filtres type/statut + pagination ; détail dépliable (message complet) ;
 * marquage traité / réouverture. Signal-first / OnPush / SSR-safe.
 */
@Component({
  selector: 'app-admin-contact',
  standalone: true,
  imports: [CommonModule, TranslateModule, PaginationComponent, EmptyStateComponent, SelectComponent],
  templateUrl: './admin-contact.html',
  styleUrl: './admin-contact.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminContact implements OnInit {
  private static readonly PAGE_SIZE = 20;

  private readonly platformId = inject(PLATFORM_ID);
  private readonly contact = inject(ContactService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);
  public readonly requests = signal<ContactRequestItem[]>([]);
  public readonly total = signal(0);
  public readonly page = signal(1);

  public readonly typeFilter = signal<TypeFilter>('all');
  public readonly statusFilter = signal<StatusFilter>('new');

  /** Demande dont le message complet est déplié (une seule à la fois). */
  public readonly expandedId = signal<number | null>(null);
  /** Demande dont le changement de statut est en cours (verrou par ligne). */
  public readonly processingId = signal<number | null>(null);

  public readonly typeOptions = keyedOptions<TypeFilter>(['all', 'problem', 'feedback'], 'admin.contact.type.');
  public readonly statusOptions = keyedOptions<StatusFilter>(['all', 'new', 'processed'], 'admin.contact.status.');

  public readonly pageSize = AdminContact.PAGE_SIZE;
  public readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.total() / AdminContact.PAGE_SIZE)),
  );
  public readonly isEmpty = computed(() => !this.loading() && this.requests().length === 0);

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.reload();
  }

  public reload(): void {
    this.loading.set(true);
    this.error.set(null);
    this.expandedId.set(null);

    const type = this.typeFilter();
    const status = this.statusFilter();

    this.contact
      .getRequests(
        this.page(),
        AdminContact.PAGE_SIZE,
        type === 'all' ? undefined : type,
        status === 'all' ? undefined : status,
      )
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (result) => {
          this.requests.set(result.items);
          this.total.set(result.total);
        },
        error: () => this.error.set(this.translate.instant('admin.contact.loadError')),
      });
  }

  public setTypeFilter(value: TypeFilter): void {
    if (this.typeFilter() === value) return;
    this.typeFilter.set(value);
    this.page.set(1);
    this.reload();
  }

  public setStatusFilter(value: StatusFilter): void {
    if (this.statusFilter() === value) return;
    this.statusFilter.set(value);
    this.page.set(1);
    this.reload();
  }

  public goToPage(page: number): void {
    if (page < 1 || page > this.totalPages() || page === this.page()) return;
    this.page.set(page);
    this.reload();
  }

  public toggleDetail(request: ContactRequestItem): void {
    this.expandedId.update((current) => (current === request.id ? null : request.id));
  }

  /** Marque traité ou rouvre la demande selon son statut courant. */
  public async toggleStatus(request: ContactRequestItem): Promise<void> {
    if (this.processingId() !== null) return;

    const target: ContactRequestStatus = request.status === 'new' ? 'processed' : 'new';
    this.processingId.set(request.id);

    try {
      await firstValueFrom(this.contact.setStatus(request.id, target));
      this.toaster.success(this.translate.instant('admin.contact.actionSuccess'));
      this.afterMutation();
    } catch (err: unknown) {
      const message =
        (err as { error?: { message?: string } })?.error?.message ??
        this.translate.instant('admin.contact.actionError');
      this.toaster.error(message);
    } finally {
      this.processingId.set(null);
    }
  }

  /**
   * Recharge après traitement, en reculant d'une page si on vient de vider la dernière.
   * Évite l'écran vide trompeur sur une page > 1 qui ne contient plus d'items.
   */
  private afterMutation(): void {
    if (this.requests().length === 1 && this.page() > 1) {
      this.page.update((p) => p - 1);
    }
    this.reload();
  }

  public trackRequest(_i: number, request: ContactRequestItem): number {
    return request.id;
  }
}
