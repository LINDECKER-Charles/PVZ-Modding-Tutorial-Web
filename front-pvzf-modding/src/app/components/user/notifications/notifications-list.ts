import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Router } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { CommonModule } from '@angular/common';

import { NotificationService } from '../../../services/request/user/notification.service';
import { NotificationStoreService } from '../../../services/user/notification-store.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import {
  NotificationDto,
  NotificationFamily,
  notificationFamily,
  notificationIcon,
} from '../../../models/user/notification.model';
import { localizeCommands } from '../../../pipes/loc-link.pipe';
import { NotificationTextPipe } from '../../../pipes/notification-text.pipe';
import { spriteAvif, spriteWebp } from '../../../services/utils/sprite-derivatives';

import { PageHeadComponent } from '../../shared/page-head/page-head';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { ErrorStateComponent } from '../../shared/error-state/error-state';
import { SkeletonLinesComponent } from '../../shared/skeleton/skeleton-lines';
import { PaginationComponent } from '../../shared/pagination/pagination';
import { RoleBadgeComponent } from '../../shared/role-badge/role-badge.component';

/** Filtre par famille de notification (segment de la barre d'onglets). */
interface NotifFilter {
  /** Identifiant stable (clé i18n + tracking). */
  readonly id: string;
  /** Familles couvertes ; `null` = méta-filtre (all / unread). */
  readonly families: readonly NotificationFamily[] | null;
}

/** Bornes temporelles d'un groupe (today / yesterday / earlier). */
type NotifGroupKey = 'today' | 'yesterday' | 'earlier';

/** Ligne enrichie prête à l'affichage (famille + icône précalculées). */
interface NotifView {
  readonly notif: NotificationDto;
  readonly family: NotificationFamily;
  readonly iconImg: string | null;
  readonly iconImgAvif: string | null;
  readonly iconImgWebp: string | null;
  readonly iconEmoji: string | null;
  readonly group: NotifGroupKey;
}

/** En-tête de groupe suivi de ses lignes (rendu à plat dans le template). */
interface NotifGroupView {
  readonly key: NotifGroupKey;
  readonly rows: readonly NotifView[];
}

/**
 * Endpoint `DELETE /notifications/{id}` indisponible côté backend (seul le
 * `clearAll` global existe). Tant que `false`, l'action « supprimer » par ligne
 * est masquée (dégradation gracieuse, cf. item 31 / fiche backend).
 */
const PER_ITEM_DELETE_AVAILABLE = false;

const DAY_MS = 86_400_000;

const FILTERS: readonly NotifFilter[] = [
  { id: 'all', families: null },
  { id: 'unread', families: null },
  { id: 'mentions', families: ['mention'] },
  { id: 'replies', families: ['reply'] },
  { id: 'reactions', families: ['reaction'] },
  { id: 'messages', families: ['message'] },
  { id: 'moderation', families: ['moderation'] },
  { id: 'announcements', families: ['announce'] },
];

/**
 * Centre de notifications complet : liste paginée, marquage lu au clic,
 * filtres par type, groupes temporels et états riches. Signal-first / OnPush.
 * Synchronise le store partagé (cloche du header) sur les mutations pour garder
 * le compteur exact, et préserve le temps réel SignalR (le store pousse les
 * nouveaux items au compteur ; cette vue se rafraîchit au prochain `load`).
 *
 * NOTE filtrage : le backend ne filtre pas encore par type/isRead, donc le
 * filtrage est appliqué côté client sur la page courante (dégradation gracieuse).
 */
@Component({
  selector: 'app-notifications-list',
  standalone: true,
  imports: [
    CommonModule,
    TranslateModule,
    NotificationTextPipe,
    PageHeadComponent,
    EmptyStateComponent,
    ErrorStateComponent,
    SkeletonLinesComponent,
    PaginationComponent,
    RoleBadgeComponent,
  ],
  templateUrl: './notifications-list.html',
  styleUrl: './notifications-list.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationsListComponent implements OnInit {

  private readonly service = inject(NotificationService);
  private readonly store = inject(NotificationStoreService);
  private readonly language = inject(LanguageService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly cdr = inject(ChangeDetectorRef);

  public readonly items = signal<NotificationDto[]>([]);
  public readonly total = signal<number>(0);
  public readonly loading = signal<boolean>(false);
  public readonly hasError = signal<boolean>(false);

  public readonly limit = signal<number>(20);
  public readonly offset = signal<number>(0);

  public readonly activeFilter = signal<string>('all');

  public readonly filters = FILTERS;
  public readonly showDelete = PER_ITEM_DELETE_AVAILABLE;

  public readonly hasUnread = this.store.unreadCount;

  public readonly pageSize = this.limit;

  public readonly currentPage = computed(() =>
    Math.floor(this.offset() / this.limit()) + 1
  );

  /** Lignes enrichies (famille + icône) dérivées de la page brute. */
  private readonly views = computed<NotifView[]>(() => {
    const now = Date.now();
    return this.items().map((notif) => {
      const family = notificationFamily(notif.type);
      const icon = notificationIcon(family);
      const iconImg = icon.img ? `/assets/pvzf/${icon.img}` : null;
      return {
        notif,
        family,
        iconImg,
        iconImgAvif: spriteAvif(iconImg),
        iconImgWebp: spriteWebp(iconImg),
        iconEmoji: icon.emoji ?? null,
        group: this.groupOf(notif.createdAt, now),
      };
    });
  });

  /** Lignes visibles après application du filtre actif (client-side). */
  public readonly filtered = computed<NotifView[]>(() => {
    const id = this.activeFilter();
    const def = FILTERS.find((f) => f.id === id);
    if (!def || id === 'all') return this.views();
    if (id === 'unread') return this.views().filter((v) => !v.notif.isRead);
    const families = def.families;
    if (!families) return this.views();
    return this.views().filter((v) => families.includes(v.family));
  });

  /** Lignes regroupées par tranche temporelle, ordre stable today→earlier. */
  public readonly groups = computed<NotifGroupView[]>(() => {
    const order: NotifGroupKey[] = ['today', 'yesterday', 'earlier'];
    const buckets = new Map<NotifGroupKey, NotifView[]>();
    for (const view of this.filtered()) {
      const bucket = buckets.get(view.group);
      if (bucket) bucket.push(view);
      else buckets.set(view.group, [view]);
    }
    return order
      .filter((key) => buckets.has(key))
      .map((key) => ({ key, rows: buckets.get(key)! }));
  });

  /** Compteur d'éléments non lus dans la page courante (badge onglet « unread »). */
  public readonly unreadInPage = computed(() =>
    this.views().filter((v) => !v.notif.isRead).length
  );

  public readonly pageCount = computed(() => {
    const limit = this.limit();
    return limit > 0 ? Math.max(1, Math.ceil(this.total() / limit)) : 1;
  });

  /** État vide global (aucune notification, tous filtres confondus). */
  public readonly isEmptyGlobal = computed(() => this.items().length === 0);

  /** Vide pour le filtre courant alors que des notifications existent. */
  public readonly isEmptyFiltered = computed(
    () => this.items().length > 0 && this.filtered().length === 0
  );

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  public async load(): Promise<void> {
    this.loading.set(true);
    this.hasError.set(false);
    try {
      const page = await firstValueFrom(this.service.list(this.limit(), this.offset()));
      this.items.set(page.items);
      this.total.set(page.total);
    } catch (error) {
      console.error(error);
      this.hasError.set(true);
      this.toaster.error(this.errorMessage(error));
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  public selectFilter(id: string): void {
    if (this.activeFilter() === id) return;
    this.activeFilter.set(id);
  }

  /** Clic sur une notification : marque lu (local + store + backend) puis navigue. */
  public async open(notif: NotificationDto): Promise<void> {
    if (!notif.isRead) {
      this.markReadLocal(notif.id);
      void this.store.markRead(notif.id);
    }

    if (notif.link) {
      const commands = localizeCommands(notif.link, this.language.current());
      if (typeof commands === 'string') {
        void this.router.navigateByUrl(commands);
      } else {
        void this.router.navigate(commands);
      }
    }
  }

  /** Marque une notification lue sans naviguer (bouton ✓ de la ligne). */
  public async markRead(notif: NotificationDto): Promise<void> {
    if (notif.isRead) return;
    this.markReadLocal(notif.id);
    await this.store.markRead(notif.id);
  }

  /**
   * Supprime une notification (optimiste). Désactivé tant que l'endpoint
   * `DELETE /notifications/{id}` n'est pas exposé (cf. `PER_ITEM_DELETE_AVAILABLE`).
   */
  public async deleteOne(notif: NotificationDto): Promise<void> {
    if (!this.showDelete) return;
    this.items.update((list) => list.filter((n) => n.id !== notif.id));
    this.total.update((t) => Math.max(0, t - 1));
    // Câblage backend en attente : `await this.store.delete(notif.id)`.
  }

  public async markAllRead(): Promise<void> {
    this.items.update((list) => list.map((n) => ({ ...n, isRead: true })));
    await this.store.markAllRead();
  }

  /** Supprime toutes les notifications après confirmation, puis vide la vue paginée + le store. */
  public async clearAll(): Promise<void> {
    if (this.items().length === 0) return;
    if (!confirm(this.translate.instant('notifications.clearAllConfirm'))) return;

    this.items.set([]);
    this.total.set(0);
    this.offset.set(0);
    await this.store.clearAll();
  }

  public async goToPage(page: number): Promise<void> {
    const target = Math.max(0, (page - 1) * this.limit());
    if (target === this.offset()) return;
    this.offset.set(target);
    await this.load();
  }

  public trackByGroup(_index: number, group: NotifGroupView): string {
    return group.key;
  }

  public trackByView(_index: number, view: NotifView): number {
    return view.notif.id;
  }

  private markReadLocal(id: number): void {
    this.items.update((list) =>
      list.map((n) => (n.id === id ? { ...n, isRead: true } : n))
    );
  }

  private groupOf(createdAt: string, now: number): NotifGroupKey {
    const created = new Date(createdAt).getTime();
    if (Number.isNaN(created)) return 'earlier';
    const startOfToday = new Date(now).setHours(0, 0, 0, 0);
    if (created >= startOfToday) return 'today';
    if (created >= startOfToday - DAY_MS) return 'yesterday';
    return 'earlier';
  }

  private errorMessage(error: unknown): string {
    const err = error as { error?: { message?: string } };
    return err?.error?.message ?? this.translate.instant('notifications.loadError');
  }
}
