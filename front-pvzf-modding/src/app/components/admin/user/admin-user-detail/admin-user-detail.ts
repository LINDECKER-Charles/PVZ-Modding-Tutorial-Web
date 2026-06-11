import {ChangeDetectionStrategy, Component, DestroyRef, OnInit, PLATFORM_ID, WritableSignal, computed, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {isPlatformBrowser} from '@angular/common';
import {ActivatedRoute, Router, RouterModule} from '@angular/router';
import {HttpErrorResponse} from '@angular/common/http';
import {catchError, of} from 'rxjs';
import {finalize} from 'rxjs/operators';
import {TranslateModule, TranslateService} from '@ngx-translate/core';
import {AdminRequest} from '../../../../services/request/admin/admin-request';
import {ModerationService} from '../../../../services/request/moderation/moderation.service';
import {AuthService} from '../../../../services/request/auth.service';
import {UserModel} from '../../../../models/user/user.model';
import {AuditLogEntry} from '../../../../models/audit/audit-log.model';
import {Role, Roles, canActOn, rank} from '../../../../models/user/roles';
import {RevealDirective} from '../../../../directives/reveal.directive';
import {UserContentItem} from '../../../../models/admin/admin-user-content.model';
import {AdminConversationMessageItem, AdminUserConversationItem, AdminUserMediaItem} from '../../../../models/admin/admin-moderation.model';
import {LanguageService} from '../../../../services/core/language';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';
import { ModerationModalComponent } from '../../../shared/moderation-modal/moderation-modal';
import { AdminUserDetailTab, MediaThumbState, contentItemKey, pageCount } from './admin-user-detail.utils';
import { AdminUserProfileHead } from './profile-head/admin-user-profile-head';
import { AdminUserModerationPanel } from './moderation-panel/admin-user-moderation-panel';
import { AdminUserInfoPanel } from './info-panel/admin-user-info-panel';
import { AdminUserContentPanel } from './content-panel/admin-user-content-panel';
import { AdminUserConversationsPanel } from './conversations-panel/admin-user-conversations-panel';
import { AdminUserMediaPanel } from './media-panel/admin-user-media-panel';
import { AdminUserActivityPanel } from './activity-panel/admin-user-activity-panel';

/**
 * Fiche utilisateur admin — orchestrateur : charge le profil et les données
 * de chaque onglet (paresseusement), garde les confirmations et le dispatch
 * des actions de modération. La présentation est déléguée aux sous-composants
 * de section (profile-head, moderation/info/content/conversations/media/activity).
 */
@Component({
  selector: 'app-admin-user-detail',
  standalone: true,
  imports: [
    RouterModule,
    TranslateModule,
    RevealDirective,
    ModerationModalComponent,
    LocLinkPipe,
    AdminUserProfileHead,
    AdminUserModerationPanel,
    AdminUserInfoPanel,
    AdminUserContentPanel,
    AdminUserConversationsPanel,
    AdminUserMediaPanel,
    AdminUserActivityPanel,
  ],
  templateUrl: './admin-user-detail.html',
  styleUrl: './admin-user-detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserDetail implements OnInit {
  public readonly loading = signal(true);
  public readonly error = signal('');

  public readonly user = signal<UserModel | null>(null);
  public readonly userImage = signal<string | null>(null);

  public readonly recentActions = signal<AuditLogEntry[]>([]);
  public readonly logsLoading = signal(false);
  public readonly logsError = signal<string | null>(null);

  private readonly recentActionsLimit = 20;

  /** Onglet actif de la fiche (chargement paresseux par onglet). */
  public readonly activeTab = signal<AdminUserDetailTab>('details');

  public readonly content = signal<UserContentItem[]>([]);
  public readonly contentTotal = signal(0);
  public readonly contentPage = signal(1);
  public readonly contentPageSize = 20;
  public readonly contentLoading = signal(false);
  public readonly contentError = signal<string | null>(null);
  public readonly contentLoaded = signal(false);

  // ===== Onglet "Messages" — liste des conversations (FIX-3) =====
  public readonly conversations = signal<AdminUserConversationItem[]>([]);
  public readonly conversationsTotal = signal(0);
  public readonly conversationsPage = signal(1);
  public readonly conversationsPageSize = 20;
  public readonly conversationsLoading = signal(false);
  public readonly conversationsError = signal<string | null>(null);
  public readonly conversationsLoaded = signal(false);

  // ===== Panneau détail d'une conversation (messages envoyés ET reçus) =====
  public readonly selectedConversation = signal<AdminUserConversationItem | null>(null);
  public readonly convoMessages = signal<AdminConversationMessageItem[]>([]);
  public readonly convoMessagesTotal = signal(0);
  public readonly convoMessagesPage = signal(1);
  public readonly convoMessagesPageSize = 30;
  public readonly convoMessagesLoading = signal(false);
  public readonly convoMessagesError = signal<string | null>(null);
  /** Vignettes des images de la conversation ouverte (blob authentifié), par chemin de stockage. */
  public readonly convoThumbs = signal<Record<string, MediaThumbState>>({});
  private readonly convoThumbUrls = new Set<string>();

  // ===== Onglet "Médias" (images uploadées, feature 20) =====
  public readonly media = signal<AdminUserMediaItem[]>([]);
  public readonly mediaTotal = signal(0);
  public readonly mediaPage = signal(1);
  public readonly mediaPageSize = 20;
  public readonly mediaLoading = signal(false);
  public readonly mediaError = signal<string | null>(null);
  public readonly mediaLoaded = signal(false);
  /** Vignettes de l'onglet Médias (blob authentifié), par chemin de stockage. */
  public readonly mediaThumbs = signal<Record<string, MediaThumbState>>({});
  private readonly mediaThumbUrls = new Set<string>();

  /** Clé `${type}:${id}` de l'item en attente de confirmation de suppression. */
  public readonly pendingDeleteKey = signal<string | null>(null);
  /** Clé `${type}:${id}` de l'item en cours de suppression (requête en vol). */
  public readonly deletingKey = signal<string | null>(null);

  /** Modale de gel : true pendant la saisie du motif. */
  public readonly freezeModalOpen = signal(false);
  /** Action de gel/dégel en vol. */
  public readonly freezing = signal(false);

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly moderation = inject(ModerationService);
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  /** True when the current admin outranks the displayed user. */
  public readonly canModerate = computed(() => {
    const target = this.user();
    return !!target && canActOn(this.authService.getUser()?.role, target.role);
  });

  /** Cible gelée (rôle BANNED) — garde du dégel. */
  public readonly isTargetFrozen = computed(() => this.user()?.role === Roles.Banned);

  public readonly contentTotalPages = computed(() => pageCount(this.contentTotal(), this.contentPageSize));
  public readonly conversationsTotalPages = computed(() => pageCount(this.conversationsTotal(), this.conversationsPageSize));
  public readonly convoMessagesTotalPages = computed(() => pageCount(this.convoMessagesTotal(), this.convoMessagesPageSize));
  public readonly mediaTotalPages = computed(() => pageCount(this.mediaTotal(), this.mediaPageSize));

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.revokeThumbUrls(this.mediaThumbUrls);
      this.revokeThumbUrls(this.convoThumbUrls);
    });
  }

  /** Rôle de l'admin courant (transmis au panneau de modération). */
  public actorRole(): Role | string | undefined {
    return this.authService.getUser()?.role;
  }

  public ngOnInit(): void {
    // Aligné sur admin-users / profil : aucune requête HTTP ni
    // URL.createObjectURL (indisponible côté serveur) pendant le SSR.
    if (!isPlatformBrowser(this.platformId)) return;

    const email = this.route.snapshot.paramMap.get('email');
    if (!email) {
      this.error.set(this.translate.instant('admin.userDetail.errorEmailNotFound'));
      this.loading.set(false);
      return;
    }

    this.adminRequest.getUser(email)
      .pipe(finalize(() => this.loading.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (user) => {
          this.user.set(user);
          if (user.id != null) this.loadRecentActions(user.id);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('admin.userDetail.errorLoadProfile')));
        }
      });

    this.adminRequest.getUserPdp(email)
      .pipe(catchError(() => of(null)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (blob) => {
          if (blob) {
            this.userImage.set(URL.createObjectURL(blob));
          }
        }
      });
  }

  private loadRecentActions(userId: number): void {
    this.logsLoading.set(true);
    this.logsError.set(null);

    this.adminRequest.getAuditLogs({ userId, limit: this.recentActionsLimit })
      .pipe(finalize(() => this.logsLoading.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => {
          this.recentActions.set(page.entries);
        },
        error: () => {
          this.logsError.set(this.translate.instant('admin.userDetail.errorLoadLogs'));
        }
      });
  }

  /**
   * Mirrors the back-end PatchUserRole guards: the actor must strictly outrank
   * both the target's current role (canModerate) and the role being granted.
   */
  public canGrantRole(role: Role): boolean {
    return this.canModerate() && rank(this.authService.getUser()?.role) > rank(role);
  }

  public banUnban(ban = true): void {
    const target = this.user();
    if (!target || !this.canModerate()) return;

    this.adminRequest.banUser(target.email, ban)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.user.update((u) => u ? { ...u, role: ban ? Roles.Banned : Roles.User } : u);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('admin.userDetail.errorBanStatus')));
        }
      });
  }

  public changeRole(role: Role): void {
    const target = this.user();
    if (!target || role === Roles.SuperAdmin) return;
    if (!this.canGrantRole(role)) return;

    const confirmed = confirm(this.translate.instant('admin.userDetail.confirmChangeRole', { role, email: target.email }));
    if (!confirmed) return;

    this.adminRequest.updateUserRole(target.email, role)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.user.update((u) => u ? { ...u, role: res.role } : u);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('admin.userDetail.errorChangeRole')));
        }
      });
  }

  public delete(): void {
    const target = this.user();
    if (!target || !this.canModerate()) return;

    const confirmed = confirm(this.translate.instant('admin.userDetail.confirmDelete', { email: target.email }));
    if (!confirmed) return;

    this.adminRequest.deleteUser(target.email)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.router.navigate(['/', this.language.current(), 'admin', 'users']),
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('admin.userDetail.errorDelete')));
        }
      });
  }

  // ===== Gel de compte (MODDER+) =====

  /** Ouvre la modale motif pour geler la cible (si l'acteur la surclasse). */
  public openFreezeModal(): void {
    if (!this.canModerate()) return;
    this.freezeModalOpen.set(true);
  }

  public cancelFreeze(): void {
    this.freezeModalOpen.set(false);
  }

  public confirmFreeze(reason: string): void {
    const target = this.user();
    if (!target || target.id == null || !this.canModerate()) return;

    this.freezing.set(true);
    this.moderation.freezeUser(target.id, reason)
      .pipe(finalize(() => {
        this.freezing.set(false);
        this.freezeModalOpen.set(false);
      }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.user.update((u) => u ? {
            ...u,
            previousRole: u.role,
            role: Roles.Banned,
            frozenReason: reason,
            frozenAt: new Date().toISOString(),
          } : u);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('moderation.actionError')));
        }
      });
  }

  /** Dégèle la cible : le back restaure le rôle précédent. */
  public unfreeze(): void {
    const target = this.user();
    if (!target || target.id == null || !this.isTargetFrozen()) return;

    this.freezing.set(true);
    this.moderation.unfreezeUser(target.id)
      .pipe(finalize(() => this.freezing.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.user.update((u) => u ? {
            ...u,
            role: u.previousRole || Roles.User,
            frozenReason: null,
            frozenAt: null,
            previousRole: null,
          } : u);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('moderation.actionError')));
        }
      });
  }

  // ===== Onglets (chargement paresseux) =====

  public selectTab(tab: AdminUserDetailTab): void {
    if (this.activeTab() === tab) return;
    this.activeTab.set(tab);
    if (this.user()?.id == null) return;
    if (tab === 'content' && !this.contentLoaded()) this.loadContent(1);
    if (tab === 'messages' && !this.conversationsLoaded()) this.loadConversations(1);
    if (tab === 'media' && !this.mediaLoaded()) this.loadMedia(1);
    // L'onglet « Activité » réutilise `recentActions()` déjà chargé au démarrage
    // (loadRecentActions dans ngOnInit) : aucun rechargement à l'activation.
  }

  // ===== Onglet Contenu : pagination + suppression en deux temps =====

  public goToContentPage(target: number): void {
    const bounded = Math.min(Math.max(1, target), this.contentTotalPages());
    if (bounded === this.contentPage() && this.contentLoaded()) return;
    this.loadContent(bounded);
  }

  public previousContent(): void { this.goToContentPage(this.contentPage() - 1); }
  public nextContent(): void { this.goToContentPage(this.contentPage() + 1); }

  public requestDelete(item: UserContentItem): void {
    if (item.isDeleted || !this.canModerate()) return;
    this.pendingDeleteKey.set(contentItemKey(item));
  }

  public cancelDelete(): void {
    this.pendingDeleteKey.set(null);
  }

  public confirmDelete(item: UserContentItem): void {
    if (item.isDeleted || !this.canModerate()) return;
    const key = contentItemKey(item);
    this.deletingKey.set(key);
    this.contentError.set(null);

    this.adminRequest.deleteContent(item.type, item.id)
      .pipe(finalize(() => {
        this.deletingKey.set(null);
        this.pendingDeleteKey.set(null);
      }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.content.update((items) =>
            items.map((i) => i === item ? { ...i, isDeleted: true } : i)
          );
        },
        error: (err: HttpErrorResponse) => {
          this.contentError.set(this.extractError(err, this.translate.instant('admin.userContent.deleteError')));
        }
      });
  }

  // ===== Onglet Messages — liste des conversations (FIX-3) =====

  public goToConversationsPage(target: number): void {
    const bounded = Math.min(Math.max(1, target), this.conversationsTotalPages());
    if (bounded === this.conversationsPage() && this.conversationsLoaded()) return;
    this.loadConversations(bounded);
  }
  public previousConversations(): void { this.goToConversationsPage(this.conversationsPage() - 1); }
  public nextConversations(): void { this.goToConversationsPage(this.conversationsPage() + 1); }

  private loadConversations(page: number): void {
    const userId = this.user()?.id;
    if (userId == null) return;
    this.conversationsLoading.set(true);
    this.conversationsError.set(null);
    this.conversationsPage.set(page);

    this.adminRequest.getUserConversations(userId, page, this.conversationsPageSize)
      .pipe(finalize(() => {
        this.conversationsLoading.set(false);
        this.conversationsLoaded.set(true);
      }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.conversations.set(res.items);
          this.conversationsTotal.set(res.total);
        },
        error: () => {
          this.conversationsError.set(this.translate.instant('admin.moderation.conversations.loadError'));
        }
      });
  }

  // ===== Panneau détail d'une conversation =====

  /** Ouvre le détail d'une conversation et charge ses messages (page 1). */
  public openConversation(conversation: AdminUserConversationItem): void {
    this.selectedConversation.set(conversation);
    this.convoMessages.set([]);
    this.convoMessagesTotal.set(0);
    this.convoMessagesError.set(null);
    this.loadConversationMessages(1);
  }

  /** Ferme le panneau détail et revient à la liste des conversations. */
  public closeConversation(): void {
    this.selectedConversation.set(null);
    this.convoMessages.set([]);
    this.convoMessagesTotal.set(0);
    this.convoMessagesError.set(null);
    this.revokeThumbUrls(this.convoThumbUrls);
    this.convoThumbs.set({});
  }

  public goToConvoMessagesPage(target: number): void {
    const bounded = Math.min(Math.max(1, target), this.convoMessagesTotalPages());
    if (bounded === this.convoMessagesPage()) return;
    this.loadConversationMessages(bounded);
  }
  public previousConvoMessages(): void { this.goToConvoMessagesPage(this.convoMessagesPage() - 1); }
  public nextConvoMessages(): void { this.goToConvoMessagesPage(this.convoMessagesPage() + 1); }

  private loadConversationMessages(page: number): void {
    const userId = this.user()?.id;
    const conversation = this.selectedConversation();
    if (userId == null || conversation == null) return;

    this.convoMessagesLoading.set(true);
    this.convoMessagesError.set(null);
    this.convoMessagesPage.set(page);

    this.adminRequest.getConversationMessages(userId, conversation.conversationId, page, this.convoMessagesPageSize)
      .pipe(finalize(() => this.convoMessagesLoading.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.convoMessages.set(res.items);
          this.convoMessagesTotal.set(res.total);
          this.loadThumbs(
            this.convoThumbs,
            this.convoThumbUrls,
            res.items.filter((m) => m.type === 'image' && m.imagePath).map((m) => m.imagePath!),
          );
        },
        error: () => {
          this.convoMessagesError.set(this.translate.instant('admin.moderation.conversations.messagesLoadError'));
        }
      });
  }

  // ===== Onglet Médias (feature 20) =====

  public goToMediaPage(target: number): void {
    const bounded = Math.min(Math.max(1, target), this.mediaTotalPages());
    if (bounded === this.mediaPage() && this.mediaLoaded()) return;
    this.loadMedia(bounded);
  }
  public previousMedia(): void { this.goToMediaPage(this.mediaPage() - 1); }
  public nextMedia(): void { this.goToMediaPage(this.mediaPage() + 1); }

  private loadMedia(page: number): void {
    const userId = this.user()?.id;
    if (userId == null) return;
    this.mediaLoading.set(true);
    this.mediaError.set(null);
    this.mediaPage.set(page);

    this.adminRequest.getUserMedia(userId, page, this.mediaPageSize)
      .pipe(finalize(() => {
        this.mediaLoading.set(false);
        this.mediaLoaded.set(true);
      }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.media.set(res.items);
          this.mediaTotal.set(res.total);
          this.loadThumbs(this.mediaThumbs, this.mediaThumbUrls, res.items.map((i) => i.path));
        },
        error: () => {
          this.mediaError.set(this.translate.instant('admin.moderation.media.loadError'));
        }
      });
  }

  // ===== Vignettes (aperçu authentifié, cf. Stockage>Statistique) =====

  /**
   * Charge chaque vignette via l'aperçu authentifié (blob → objectURL) : la diffusion
   * statique des uploads n'est pas garantie en production, et l'endpoint média de
   * messagerie est réservé aux membres de la conversation. Révoque les objectURLs du
   * lot précédent avant de recharger (pagination, changement de conversation).
   */
  private loadThumbs(
    thumbs: WritableSignal<Record<string, MediaThumbState>>,
    objectUrls: Set<string>,
    paths: string[],
  ): void {
    const userId = this.user()?.id;
    this.revokeThumbUrls(objectUrls);

    const unique = [...new Set(paths.filter((p) => !!p))];
    thumbs.set(Object.fromEntries(unique.map((p) => [p, { status: 'loading' } as MediaThumbState])));
    if (userId == null) return;

    for (const path of unique) {
      this.adminRequest.getUserMediaFile(userId, path)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (blob) => {
            const url = URL.createObjectURL(blob);
            objectUrls.add(url);
            thumbs.update((m) => ({ ...m, [path]: { status: 'ok', url } }));
          },
          error: () => thumbs.update((m) => ({ ...m, [path]: { status: 'error' } })),
        });
    }
  }

  private revokeThumbUrls(objectUrls: Set<string>): void {
    for (const url of objectUrls) URL.revokeObjectURL(url);
    objectUrls.clear();
  }

  private loadContent(page: number): void {
    const userId = this.user()?.id;
    if (userId == null) return;
    this.contentLoading.set(true);
    this.contentError.set(null);
    this.contentPage.set(page);

    this.adminRequest.getUserContent(userId, page, this.contentPageSize)
      .pipe(finalize(() => {
        this.contentLoading.set(false);
        this.contentLoaded.set(true);
      }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.content.set(res.items);
          this.contentTotal.set(res.total);
        },
        error: () => {
          this.contentError.set(this.translate.instant('admin.userContent.loadError'));
        }
      });
  }

  private extractError(error: HttpErrorResponse, fallback: string): string {
    const payload = error.error as { message?: string; missingCards?: string[]; missingCardIds?: number[] } | null;
    if (payload?.missingCards?.length) {
      return `${payload.message ?? fallback} (${payload.missingCards.join(', ')})`;
    }
    if (payload?.missingCardIds?.length) {
      return `${payload.message ?? fallback} (IDs: ${payload.missingCardIds.join(', ')})`;
    }
    return payload?.message ?? fallback;
  }
}
