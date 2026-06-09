import { computed, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { firstValueFrom } from 'rxjs';

import {
  ConversationDto,
  IncomingMessagePayload,
  MessageDto,
  PresenceChangedPayload,
} from '../../models/user/message.model';
import { ImageSendEvent, MessagingService } from '../request/user/messaging.service';
import { UserRequestService } from '../request/user/user-request.service';
import { Observable } from 'rxjs';
import { tap } from 'rxjs/operators';
import { TranslateService } from '@ngx-translate/core';

/** Clé i18n de l'aperçu (liste de conversations) d'un message image. */
const IMAGE_PREVIEW_KEY = 'messaging.imagePreviewLabel';

/** Taille de page de l'historique d'une conversation. */
const MESSAGES_PAGE_SIZE = 30;
/** Taille de page de la liste de conversations. */
const CONVERSATIONS_PAGE_SIZE = 30;

/**
 * Magasin signal-first de la messagerie privée.
 *
 * Source de vérité unique pour la page `/messages` et le badge du header :
 * liste des conversations triée par `updatedAt`, compteur global de non-lus,
 * et état de la conversation active (id + messages + curseur de pagination).
 *
 * Alimenté en temps réel par `NotificationSignalRService` via `pushIncoming(...)`
 * (le service SignalR injecte le store, jamais l'inverse : aucun cycle).
 * SSR-safe : aucun appel réseau hors navigateur.
 */
@Injectable({
  providedIn: 'root',
})
export class MessagingStoreService {

  private readonly rest = inject(MessagingService);
  private readonly userRest = inject(UserRequestService);
  private readonly translate = inject(TranslateService);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  /** Libellé localisé de l'aperçu d'un message image (charte : pas d'émoji). */
  private imagePreviewLabel(): string {
    return this.translate.instant(IMAGE_PREVIEW_KEY);
  }

  /** Id de l'utilisateur courant (pour aligner les bulles). Résolu paresseusement. */
  private readonly currentUserIdState = signal<number | null>(null);

  private readonly conversationsState = signal<ConversationDto[]>([]);
  private readonly unreadTotalState = signal<number>(0);

  private readonly activeIdState = signal<number | null>(null);
  private readonly messagesState = signal<MessageDto[]>([]);
  private readonly messagesTotalState = signal<number>(0);
  private readonly loadingMessagesState = signal<boolean>(false);

  /** Conversations, déjà triées par `updatedAt` décroissant. */
  public readonly conversations = this.conversationsState.asReadonly();
  /** Compteur global de messages non lus (toutes conversations). */
  public readonly unreadTotal = this.unreadTotalState.asReadonly();
  public readonly currentUserId = this.currentUserIdState.asReadonly();

  public readonly activeConversationId = this.activeIdState.asReadonly();
  /** Messages de la conversation active, ordonnés chronologiquement (ancien -> récent). */
  public readonly messages = this.messagesState.asReadonly();
  public readonly loadingMessages = this.loadingMessagesState.asReadonly();

  /** La conversation active a-t-elle un historique plus ancien à charger ? */
  public readonly hasMoreMessages = computed(
    () => this.messagesState().length < this.messagesTotalState(),
  );

  public readonly activeConversation = computed(() => {
    const id = this.activeIdState();
    return id == null ? null : this.conversationsState().find((c) => c.id === id) ?? null;
  });

  /**
   * Amorçage au démarrage navigateur : id utilisateur + compteur global de non-lus.
   * Idempotent et tolérant aux erreurs réseau.
   */
  public async load(): Promise<void> {
    if (!this.isBrowser) return;
    await Promise.all([this.ensureCurrentUserId(), this.refreshUnreadTotal()]);
  }

  /** Charge la liste paginée des conversations (remplace l'état). */
  public async loadConversations(): Promise<void> {
    if (!this.isBrowser) return;
    try {
      const page = await firstValueFrom(
        this.rest.listConversations(CONVERSATIONS_PAGE_SIZE, 0),
      );
      this.conversationsState.set(this.sortConversations(page.items));
      this.recomputeUnreadTotal();
    } catch (error) {
      console.error('Messagerie : chargement des conversations échoué', error);
    }
  }

  /**
   * Ouvre une conversation : charge la première page de messages (la plus récente),
   * la marque comme lue, et la définit comme active.
   */
  public async loadConversation(conversationId: number): Promise<void> {
    if (!this.isBrowser) return;

    this.activeIdState.set(conversationId);
    this.messagesState.set([]);
    this.messagesTotalState.set(0);
    this.loadingMessagesState.set(true);

    try {
      const page = await firstValueFrom(
        this.rest.listMessages(conversationId, MESSAGES_PAGE_SIZE, 0),
      );
      // L'API renvoie les plus récents en tête : on stocke en ordre chronologique.
      this.messagesState.set(this.sortMessages(page.items));
      this.messagesTotalState.set(page.total);
    } catch (error) {
      console.error('Messagerie : chargement de la conversation échoué', error);
    } finally {
      this.loadingMessagesState.set(false);
    }

    await this.markRead(conversationId);
  }

  /** Charge une page d'historique plus ancien dans la conversation active. */
  public async loadOlderMessages(): Promise<void> {
    if (!this.isBrowser) return;
    const conversationId = this.activeIdState();
    if (conversationId == null || !this.hasMoreMessages() || this.loadingMessagesState()) return;

    this.loadingMessagesState.set(true);
    try {
      const page = await firstValueFrom(
        this.rest.listMessages(conversationId, MESSAGES_PAGE_SIZE, this.messagesState().length),
      );
      // Préfixe l'historique plus ancien, en dédoublonnant.
      this.messagesState.update((current) => this.sortMessages(this.mergeUnique(page.items, current)));
      this.messagesTotalState.set(page.total);
    } catch (error) {
      console.error('Messagerie : chargement historique échoué', error);
    } finally {
      this.loadingMessagesState.set(false);
    }
  }

  /** Quitte la conversation active (ex. retour à la liste sur mobile). */
  public closeConversation(): void {
    this.activeIdState.set(null);
    this.messagesState.set([]);
    this.messagesTotalState.set(0);
  }

  /**
   * Envoie un message dans la conversation `conversationId`. Append optimiste de la
   * réponse serveur (source de vérité, dédoublonnée par id) et remontée de la conv en tête.
   */
  public async send(conversationId: number, body: string): Promise<MessageDto | null> {
    const trimmed = body.trim();
    if (!trimmed || !this.isBrowser) return null;

    try {
      const message = await firstValueFrom(this.rest.sendMessage(conversationId, trimmed));
      this.appendMessageIfActive(message);
      this.applyLastMessage(conversationId, this.previewOf(message), message.createdAt);
      return message;
    } catch (error) {
      console.error('Messagerie : envoi échoué', error);
      throw error;
    }
  }

  /**
   * Envoie une PHOTO dans `conversationId` en exposant la progression d'upload (0..100).
   * À réception du message persisté (`done`), applique le même traitement optimiste que `send`
   * (append dans le fil actif, remontée de la conversation). L'appelant (composant) consomme
   * les événements pour la barre de progression et gère l'échec. SSR-safe.
   */
  public sendImage(conversationId: number, file: File): Observable<ImageSendEvent> {
    return this.rest.sendImageWithProgress(conversationId, file).pipe(
      tap((event) => {
        if (event.kind === 'done') {
          this.appendMessageIfActive(event.message);
          this.applyLastMessage(conversationId, this.previewOf(event.message), event.message.createdAt);
        }
      }),
    );
  }

  /**
   * Marque la conversation comme lue (optimiste sur le compteur global et le badge
   * de la conversation, puis persiste).
   */
  public async markRead(conversationId: number): Promise<void> {
    const target = this.conversationsState().find((c) => c.id === conversationId);
    const previousUnread = target?.unreadCount ?? 0;
    if (previousUnread > 0) {
      this.conversationsState.update((list) =>
        list.map((c) => (c.id === conversationId ? { ...c, unreadCount: 0 } : c)),
      );
      this.unreadTotalState.update((c) => Math.max(0, c - previousUnread));
    }

    if (!this.isBrowser) return;
    try {
      await firstValueFrom(this.rest.markRead(conversationId));
    } catch (error) {
      console.error('Messagerie : markRead échoué', error);
      void this.refreshUnreadTotal();
    }
  }

  /**
   * Réception temps réel (appelée par `NotificationSignalRService`).
   * - Conversation active : append le message + markRead (l'utilisateur la regarde).
   * - Sinon : incrémente le non-lu de la conversation et le total, remonte la conv en tête.
   *   Si la conversation est inconnue du store, resynchronise la liste.
   */
  public pushIncoming(payload: IncomingMessagePayload): void {
    // Un message envoyé par soi-même (multi-onglets) ne doit pas compter comme non-lu.
    const fromSelf = payload.senderId === this.currentUserIdState();
    const isActive = payload.conversationId === this.activeIdState();

    if (isActive) {
      const message = this.toMessage(payload);
      this.appendMessageIfActive(message);
      this.applyLastMessage(payload.conversationId, this.previewOf(message), payload.createdAt);
      if (!fromSelf) void this.markRead(payload.conversationId);
      return;
    }

    const known = this.conversationsState().some((c) => c.id === payload.conversationId);
    if (!known) {
      // Conversation jamais chargée : on resynchronise la liste.
      void this.loadConversations();
      // Compteur autoritatif si fourni (immédiateté), sinon refresh réseau de repli.
      if (payload.unreadTotal != null && !fromSelf) {
        this.unreadTotalState.set(payload.unreadTotal);
      } else {
        void this.refreshUnreadTotal();
      }
      return;
    }

    const preview = payload.type === 'image' ? this.imagePreviewLabel() : payload.body;
    this.conversationsState.update((list) =>
      this.sortConversations(
        list.map((c) =>
          c.id === payload.conversationId
            ? {
                ...c,
                lastMessageBody: preview,
                lastMessageAt: payload.createdAt,
                updatedAt: payload.createdAt,
                unreadCount: fromSelf ? c.unreadCount : c.unreadCount + 1,
              }
            : c,
        ),
      ),
    );

    if (!fromSelf) {
      // Compteur AUTORITATIF serveur prioritaire (robuste aux events ratés / reconnexions) ;
      // repli sur l'incrément optimiste si le payload ne le porte pas.
      if (payload.unreadTotal != null) {
        this.unreadTotalState.set(payload.unreadTotal);
      } else {
        this.unreadTotalState.update((c) => c + 1);
      }
    }
  }

  /**
   * Changement de présence temps réel (appelé par `NotificationSignalRService`).
   * Met à jour, en direct, la pastille en ligne et le dernier vu de la (des) conversation(s)
   * dont l'interlocuteur correspond à `payload.userId`. No-op si aucune conversation connue.
   * En ligne -> `lastSeenAt = null` (la présence prime) ; hors-ligne -> `lastSeenAt` serveur.
   */
  public applyPresence(payload: PresenceChangedPayload): void {
    this.conversationsState.update((list) => {
      let changed = false;
      const next = list.map((c) => {
        if (c.otherUser.id !== payload.userId) return c;
        changed = true;
        return {
          ...c,
          otherUser: {
            ...c.otherUser,
            isOnline: payload.isOnline,
            lastSeenAt: payload.isOnline ? null : payload.lastSeenAt,
          },
        };
      });
      return changed ? next : list;
    });
  }

  /** Réinitialise l'état (déconnexion). */
  public reset(): void {
    this.conversationsState.set([]);
    this.unreadTotalState.set(0);
    this.activeIdState.set(null);
    this.messagesState.set([]);
    this.messagesTotalState.set(0);
    this.currentUserIdState.set(null);
  }

  // ------------------------------------------------------------------
  // Internes
  // ------------------------------------------------------------------

  private async ensureCurrentUserId(): Promise<void> {
    if (this.currentUserIdState() != null) return;
    try {
      const user = await firstValueFrom(this.userRest.getUser());
      if (user.id != null) this.currentUserIdState.set(user.id);
    } catch (error) {
      console.error('Messagerie : résolution de l\'utilisateur courant échouée', error);
    }
  }

  private async refreshUnreadTotal(): Promise<void> {
    if (!this.isBrowser) return;
    try {
      const { count } = await firstValueFrom(this.rest.unreadCount());
      this.unreadTotalState.set(count);
    } catch (error) {
      console.error('Messagerie : refresh compteur global échoué', error);
    }
  }

  private appendMessageIfActive(message: MessageDto): void {
    if (message.conversationId !== this.activeIdState()) return;
    this.messagesState.update((list) => {
      if (list.some((m) => m.id === message.id)) return list;
      return [...list, message];
    });
    this.messagesTotalState.update((t) => t + 1);
  }

  /** Met à jour l'aperçu (dernier message) d'une conversation et la remonte en tête. */
  private applyLastMessage(conversationId: number, body: string, at: string): void {
    this.conversationsState.update((list) =>
      this.sortConversations(
        list.map((c) =>
          c.id === conversationId
            ? { ...c, lastMessageBody: body, lastMessageAt: at, updatedAt: at }
            : c,
        ),
      ),
    );
  }

  private recomputeUnreadTotal(): void {
    const total = this.conversationsState().reduce((sum, c) => sum + c.unreadCount, 0);
    this.unreadTotalState.set(total);
  }

  private toMessage(payload: IncomingMessagePayload): MessageDto {
    return {
      id: payload.id,
      conversationId: payload.conversationId,
      senderId: payload.senderId,
      type: payload.type ?? 'text',
      body: payload.body,
      imageUrl: payload.imageUrl ?? null,
      srcset: payload.srcset ?? null,
      createdAt: payload.createdAt,
      readAt: null,
    };
  }

  /** Aperçu (liste de conversations) d'un message : corps texte, ou jeton image. */
  private previewOf(message: MessageDto): string {
    return message.type === 'image' ? this.imagePreviewLabel() : message.body;
  }

  private sortConversations(items: ConversationDto[]): ConversationDto[] {
    return [...items].sort(
      (a, b) => new Date(b.updatedAt).getTime() - new Date(a.updatedAt).getTime(),
    );
  }

  private sortMessages(items: MessageDto[]): MessageDto[] {
    return [...items].sort(
      (a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime(),
    );
  }

  private mergeUnique(incoming: MessageDto[], current: MessageDto[]): MessageDto[] {
    const seen = new Set(current.map((m) => m.id));
    return [...incoming.filter((m) => !seen.has(m.id)), ...current];
  }
}
