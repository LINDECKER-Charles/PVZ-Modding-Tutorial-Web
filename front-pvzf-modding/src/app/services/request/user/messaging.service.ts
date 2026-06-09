import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { PagedResult } from '../../../models/interface/paged';
import {
  ConversationDto,
  MarkReadResult,
  MessageDto,
  UnreadCountResult,
} from '../../../models/user/message.model';

/**
 * Accès REST à la messagerie privée de l'utilisateur courant.
 * Toutes les routes sont authentifiées par cookie (cf. `AbstractRequestService`)
 * et contrôlées côté serveur (un utilisateur n'agit que sur ses conversations).
 */
@Injectable({
  providedIn: 'root',
})
export class MessagingService extends AbstractRequestService {

  /** Récupère ou crée la conversation 1-à-1 avec le destinataire. */
  public getOrCreateConversation(recipientUserId: number): Observable<ConversationDto> {
    return this.httpPost<ConversationDto>(API.messages.conversations, { recipientUserId });
  }

  public listConversations(limit: number, offset: number): Observable<PagedResult<ConversationDto>> {
    return this.httpGet<PagedResult<ConversationDto>>(API.messages.conversations, { limit, offset });
  }

  public listMessages(
    conversationId: number,
    limit: number,
    offset: number,
  ): Observable<PagedResult<MessageDto>> {
    return this.httpGet<PagedResult<MessageDto>>(API.messages.conversation(conversationId), { limit, offset });
  }

  public sendMessage(conversationId: number, body: string): Observable<MessageDto> {
    return this.httpPost<MessageDto>(API.messages.base, { conversationId, body });
  }

  public markRead(conversationId: number): Observable<MarkReadResult> {
    return this.httpPost<MarkReadResult>(API.messages.read(conversationId));
  }

  public unreadCount(): Observable<UnreadCountResult> {
    return this.httpGet<UnreadCountResult>(API.messages.unreadCount);
  }
}
