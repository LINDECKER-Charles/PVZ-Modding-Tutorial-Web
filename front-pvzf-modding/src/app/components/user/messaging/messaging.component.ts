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
import { ConversationDto, MessageDto } from '../../../models/user/message.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { AvatarComponent } from '../../shared/avatar/avatar.component';

/**
 * Page `/messages` (et `/messages/:conversationId`).
 * Layout deux colonnes : liste de conversations + fil de discussion.
 * Sur mobile, l'ouverture d'une conversation bascule en vue « thread ».
 * Signal-first / OnPush. SSR-safe (le store ne fetch qu'en navigateur).
 */
@Component({
  selector: 'app-messaging',
  standalone: true,
  imports: [CommonModule, RouterLink, TranslateModule, LocLinkPipe, AvatarComponent],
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
  private readonly destroyRef = inject(DestroyRef);

  private readonly threadScroll = viewChild<ElementRef<HTMLElement>>('threadScroll');

  public readonly conversations = this.store.conversations;
  public readonly activeId = this.store.activeConversationId;
  public readonly activeConversation = this.store.activeConversation;
  public readonly messages = this.store.messages;
  public readonly loadingMessages = this.store.loadingMessages;
  public readonly hasMoreMessages = this.store.hasMoreMessages;
  public readonly currentUserId = this.store.currentUserId;

  public readonly draft = signal<string>('');
  public readonly sending = signal<boolean>(false);

  /** Compte gelé : on masque le composer (le back refuse l'envoi). */
  public readonly isFrozen = computed(() => this.auth.isFrozenSignal());

  public readonly canSend = computed(
    () => !this.isFrozen() && this.activeId() != null && this.draft().trim().length > 0 && !this.sending(),
  );

  constructor() {
    // Autoscroll en bas du fil quand le nombre de messages change (envoi/réception/ouverture).
    effect(() => {
      this.messages();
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

  public async loadOlder(): Promise<void> {
    await this.store.loadOlderMessages();
  }

  public isMine(message: MessageDto): boolean {
    return message.senderId === this.currentUserId();
  }

  public trackConversation(_i: number, c: ConversationDto): number {
    return c.id;
  }

  public trackMessage(_i: number, m: MessageDto): number {
    return m.id;
  }

  private scrollToBottom(): void {
    const el = this.threadScroll()?.nativeElement;
    if (el) el.scrollTop = el.scrollHeight;
  }
}
