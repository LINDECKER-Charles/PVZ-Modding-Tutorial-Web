import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  OnInit,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { MessagingStoreService } from '../../../services/user/messaging-store.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { ModerationService } from '../../../services/request/moderation/moderation.service';
import { ConversationDto, MessageDto, PendingImageUpload } from '../../../models/user/message.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { AvatarComponent } from '../../shared/avatar/avatar.component';
import { RoleBadgeComponent } from '../../shared/role-badge/role-badge.component';
import { IconComponent } from '../../shared/icon/icon.component';
import { ModerationModalComponent } from '../../shared/moderation-modal/moderation-modal';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { firstValueFrom } from 'rxjs';

/** Élément de fil : un message, précédé éventuellement d'un séparateur de jour (clé i18n résolue). */
interface ThreadItem {
  message: MessageDto;
  /** Clé de jour (`today`/`yesterday`/date locale) ou `null` si même jour que le précédent. */
  dayLabel: string | null;
}

/**
 * Page `/messages` (et `/messages/:conversationId`).
 * Layout deux colonnes : liste de conversations + fil de discussion.
 * Sur mobile, l'ouverture d'une conversation bascule en vue « thread ».
 * Signal-first / OnPush. SSR-safe (le store ne fetch qu'en navigateur).
 */
@Component({
  selector: 'app-messaging',
  standalone: true,
  imports: [CommonModule, RouterLink, TranslateModule, LocLinkPipe, AvatarComponent, RoleBadgeComponent, IconComponent, ModerationModalComponent, EmptyStateComponent, PvzfSpriteComponent],
  templateUrl: './messaging.component.html',
  styleUrl: './messaging.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MessagingComponent implements OnInit {

  private readonly store = inject(MessagingStoreService);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly moderation = inject(ModerationService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly threadScroll = viewChild<ElementRef<HTMLElement>>('threadScroll');

  public readonly conversations = this.store.conversations;
  public readonly activeId = this.store.activeConversationId;
  public readonly activeConversation = this.store.activeConversation;
  public readonly messages = this.store.messages;
  public readonly loadingMessages = this.store.loadingMessages;
  public readonly hasMoreMessages = this.store.hasMoreMessages;
  public readonly currentUserId = this.store.currentUserId;
  /** Bulles d'envoi d'image optimistes de la conversation active (en cours / échec). */
  public readonly activeUploads = this.store.activeUploads;
  /** Compteur global de non-lus (autoritatif, alimenté temps réel). En-tête de la liste. */
  public readonly unreadTotal = this.store.unreadTotal;

  /** Requête de recherche de conversations (filtre client : nom de l'interlocuteur + aperçu). */
  public readonly search = signal<string>('');

  /**
   * Conversations filtrées par la recherche (insensible à la casse, sur le nom de
   * l'interlocuteur et l'aperçu du dernier message). Le tri serveur (updatedAt) est préservé.
   */
  public readonly filteredConversations = computed<ConversationDto[]>(() => {
    const q = this.search().trim().toLowerCase();
    const list = this.conversations();
    if (!q) return list;
    return list.filter(
      (c) =>
        c.otherUser.username.toLowerCase().includes(q) ||
        (c.lastMessageBody ?? '').toLowerCase().includes(q),
    );
  });

  /** Fil enrichi : chaque message porte un éventuel libellé de séparateur de jour. */
  public readonly threadItems = computed<ThreadItem[]>(() => {
    const items: ThreadItem[] = [];
    let lastDay: string | null = null;
    for (const message of this.messages()) {
      const day = this.dayKey(message.createdAt);
      const dayLabel = day !== lastDay ? day : null;
      lastDay = day;
      items.push({ message, dayLabel });
    }
    return items;
  });

  /** Taille max d'image alignée sur le back (10 Mo) : garde-fou UX, la vérité reste serveur. */
  private static readonly MAX_IMAGE_BYTES = 10 * 1024 * 1024;
  /** Types image acceptés (alignés sur le back). Le serveur revalide par magic-number. */
  private static readonly ACCEPTED_IMAGE_TYPES = ['image/png', 'image/jpeg', 'image/webp', 'image/gif'];

  private readonly fileInput = viewChild<ElementRef<HTMLInputElement>>('fileInput');

  public readonly draft = signal<string>('');
  public readonly sending = signal<boolean>(false);

  /** Source de l'image ouverte en plein écran (lightbox), ou null. */
  public readonly lightboxSrc = signal<string | null>(null);

  /** Id du message reçu en attente de confirmation de signalement (modale motif). */
  public readonly reportTargetId = signal<number | null>(null);
  /** Signalement en vol (verrouille la modale). */
  public readonly reporting = signal<boolean>(false);

  /** Compte gelé : on masque le composer (le back refuse l'envoi). */
  public readonly isFrozen = computed(() => this.auth.isFrozenSignal());

  /** Un upload d'image est en cours dans la conversation active (gate anti double-envoi). */
  public readonly uploading = this.store.hasActiveUploadInProgress;

  // La saisie/envoi de texte reste utilisable pendant un upload d'image (pas de gate `uploading`).
  public readonly canSend = computed(
    () =>
      !this.isFrozen() &&
      this.activeId() != null &&
      this.draft().trim().length > 0 &&
      !this.sending(),
  );

  /**
   * L'envoi d'image est possible : conversation active, compte non gelé, et AUCUN upload
   * déjà en cours (gate anti double-envoi d'image). N'est pas bloqué par l'envoi de texte.
   */
  public readonly canAttach = computed(
    () => !this.isFrozen() && this.activeId() != null && !this.uploading(),
  );

  constructor() {
    // Autoscroll en bas du fil quand le fil change (messages ou bulles d'upload optimistes).
    effect(() => {
      this.messages();
      this.activeUploads();
      queueMicrotask(() => this.scrollToBottom());
    });
  }

  public async ngOnInit(): Promise<void> {
    await this.store.loadConversations();

    this.route.paramMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        const raw = params.get('conversationId');
        const id = raw ? Number(raw) : null;
        if (id != null && !Number.isNaN(id)) {
          if (id !== this.activeId()) void this.store.loadConversation(id);
        } else {
          this.store.closeConversation();
        }
      });
  }

  /** Ouvre une conversation : met à jour l'URL (la souscription paramMap charge le fil). */
  public openConversation(conversation: ConversationDto): void {
    void this.router.navigate(['/', this.language.current(), 'messages', conversation.id]);
  }

  /** Retour à la liste (mobile) : repasse sur `/messages`. */
  public backToList(): void {
    void this.router.navigate(['/', this.language.current(), 'messages']);
  }

  public onDraftInput(event: Event): void {
    this.draft.set((event.target as HTMLTextAreaElement).value);
  }

  /** Envoi clavier : Enter envoie, Shift+Enter insère un saut de ligne. */
  public onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      void this.send();
    }
  }

  public async send(): Promise<void> {
    const id = this.activeId();
    const body = this.draft().trim();
    if (id == null || !body || this.sending()) return;

    this.sending.set(true);
    try {
      await this.store.send(id, body);
      this.draft.set('');
    } catch {
      this.toaster.error(this.translate.instant('messaging.errorSend'));
    } finally {
      this.sending.set(false);
    }
  }

  /** Ouvre le sélecteur de fichier (bouton « joindre une photo »). */
  public openFilePicker(): void {
    if (!this.canAttach()) return;
    this.fileInput()?.nativeElement.click();
  }

  /** Sélection d'un fichier : validation locale puis upload avec progression. */
  public onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    // Réinitialise pour permettre la re-sélection du même fichier après échec.
    input.value = '';
    if (!file) return;

    const conversationId = this.activeId();
    if (conversationId == null || !this.canAttach()) return;

    if (!MessagingComponent.ACCEPTED_IMAGE_TYPES.includes(file.type)) {
      this.toaster.error(this.translate.instant('messaging.imageInvalidType'));
      return;
    }
    if (file.size > MessagingComponent.MAX_IMAGE_BYTES) {
      this.toaster.error(this.translate.instant('messaging.imageTooLarge'));
      return;
    }

    // Bulle optimiste + upload : tout le cycle de vie (en cours/succès/échec) vit dans le store.
    this.store.enqueueImageUpload(conversationId, file);
  }

  /** Relance un envoi d'image en échec (action « Réessayer » de la bulle en erreur). */
  public retryUpload(tempId: string): void {
    this.store.retryImageUpload(tempId);
  }

  /** Abandonne définitivement un envoi d'image en échec (retire la bulle). */
  public dismissUpload(tempId: string): void {
    this.store.dismissImageUpload(tempId);
  }

  public trackUpload(_i: number, upload: PendingImageUpload): string {
    return upload.tempId;
  }

  /** Ouvre une image en plein écran (lightbox). */
  public openLightbox(src: string | null): void {
    if (src) this.lightboxSrc.set(src);
  }

  /** Ferme la lightbox. */
  public closeLightbox(): void {
    this.lightboxSrc.set(null);
  }

  /** Ferme la lightbox uniquement sur clic direct du fond (pas sur l'image ni le bouton). */
  public onLightboxBackdrop(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.closeLightbox();
    }
  }

  public async loadOlder(): Promise<void> {
    await this.store.loadOlderMessages();
  }

  public isMine(message: MessageDto): boolean {
    return message.senderId === this.currentUserId();
  }

  /** Signaler un message reçu (jamais les siens). */
  public canReport(message: MessageDto): boolean {
    return !this.isMine(message);
  }

  public openReport(message: MessageDto): void {
    this.reportTargetId.set(message.id);
  }

  public cancelReport(): void {
    this.reportTargetId.set(null);
  }

  public async confirmReport(reason: string): Promise<void> {
    const id = this.reportTargetId();
    if (id == null) return;
    this.reporting.set(true);
    try {
      await firstValueFrom(this.moderation.reportMessage(id, reason));
      this.toaster.success(this.translate.instant('messaging.reportSuccess'));
      this.reportTargetId.set(null);
    } catch (error: unknown) {
      const message =
        (error as { error?: { message?: string } })?.error?.message ??
        this.translate.instant('messaging.reportError');
      this.toaster.error(message);
    } finally {
      this.reporting.set(false);
    }
  }

  public onSearchInput(event: Event): void {
    this.search.set((event.target as HTMLInputElement).value);
  }

  public clearSearch(): void {
    this.search.set('');
  }

  /**
   * Aperçu d'une conversation dans la liste : préfixé de « Vous : » quand le dernier
   * message émane de l'utilisateur courant (pas de tracking d'auteur côté liste -> on
   * s'appuie sur le fil chargé de la conversation active, sinon aucun préfixe).
   */
  public lastIsMine(conversation: ConversationDto): boolean {
    if (conversation.id !== this.activeId()) return false;
    const msgs = this.messages();
    const last = msgs[msgs.length - 1];
    return last != null && this.isMine(last);
  }

  /**
   * Libellé du séparateur de jour, déjà traduit : « Today » / « Yesterday » / date locale.
   * Le `dayLabel` du `ThreadItem` est une clé brute (`today`/`yesterday`/ISO date).
   */
  /**
   * Statut de présence de l'interlocuteur, déjà traduit : « ● En ligne » si en ligne,
   * sinon « Vu il y a X » (dernier vu relatif) ou « Hors ligne » à défaut de dernier vu.
   */
  public presenceText(user: { isOnline: boolean; lastSeenAt: string | null }): string {
    if (user.isOnline) return this.translate.instant('messaging.onlineNow');
    if (!user.lastSeenAt) return this.translate.instant('messaging.offline');
    return this.translate.instant('messaging.lastSeen', { time: this.relativeTime(user.lastSeenAt) });
  }

  /** Durée relative compacte depuis un instant ISO (« à l'instant », « 5 min », « 3 h », « 2 j »). */
  private relativeTime(iso: string): string {
    const diffMs = Date.now() - new Date(iso).getTime();
    const minutes = Math.floor(diffMs / 60_000);
    if (minutes < 1) return this.translate.instant('messaging.lastSeenJustNow');
    if (minutes < 60) return this.translate.instant('messaging.lastSeenMinutes', { n: minutes });
    const hours = Math.floor(minutes / 60);
    if (hours < 24) return this.translate.instant('messaging.lastSeenHours', { n: hours });
    const days = Math.floor(hours / 24);
    return this.translate.instant('messaging.lastSeenDays', { n: days });
  }

  public dayLabelText(day: string): string {
    if (day === 'today') return this.translate.instant('messaging.dayToday');
    if (day === 'yesterday') return this.translate.instant('messaging.dayYesterday');
    return new Date(day).toLocaleDateString(this.language.current(), {
      day: 'numeric',
      month: 'long',
      year: 'numeric',
    });
  }

  public trackConversation(_i: number, c: ConversationDto): number {
    return c.id;
  }

  public trackThreadItem(_i: number, item: ThreadItem): number {
    return item.message.id;
  }

  /** Clé de jour d'un message : `today`, `yesterday`, ou la date ISO (YYYY-MM-DD) locale. */
  private dayKey(iso: string): string {
    const date = new Date(iso);
    const today = new Date();
    const yesterday = new Date(today);
    yesterday.setDate(today.getDate() - 1);
    if (this.sameLocalDay(date, today)) return 'today';
    if (this.sameLocalDay(date, yesterday)) return 'yesterday';
    return `${date.getFullYear()}-${date.getMonth() + 1}-${date.getDate()}`;
  }

  private sameLocalDay(a: Date, b: Date): boolean {
    return (
      a.getFullYear() === b.getFullYear() &&
      a.getMonth() === b.getMonth() &&
      a.getDate() === b.getDate()
    );
  }

  private scrollToBottom(): void {
    const el = this.threadScroll()?.nativeElement;
    if (el) el.scrollTop = el.scrollHeight;
  }
}
