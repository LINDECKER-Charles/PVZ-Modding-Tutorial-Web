import { HttpClient, HttpEventType } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { filter, map } from 'rxjs/operators';

import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { environment } from '../../../../environments/environment';
import { PagedResult } from '../../../models/interface/paged';
import {
  ConversationDto,
  MarkReadResult,
  MessageDto,
  UnreadCountResult,
} from '../../../models/user/message.model';

/** Événement de progression de l'envoi d'une image en MP. */
export type ImageSendEvent =
  | { kind: 'progress'; progress: number }
  | { kind: 'done'; message: MessageDto };

/**
 * Accès REST à la messagerie privée de l'utilisateur courant.
 * Toutes les routes sont authentifiées par cookie (cf. `AbstractRequestService`)
 * et contrôlées côté serveur (un utilisateur n'agit que sur ses conversations).
 */
@Injectable({
  providedIn: 'root',
})
export class MessagingService extends AbstractRequestService {

  private readonly httpClient = inject(HttpClient);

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

  /**
   * Envoie une PHOTO dans une conversation (multipart) en rapportant la progression :
   * émet des événements `progress` (0..100) puis un unique `done` portant le message persisté.
   * Bascule sur `HttpClient` directement car `AbstractRequestService` ne propage pas les
   * `HttpEvent` (mêmes en-têtes : `withCredentials`, baseUrl `/api`). Calqué sur l'upload forum.
   */
  public sendImageWithProgress(conversationId: number, file: File): Observable<ImageSendEvent> {
    const url = `${environment.apiUrl}/api${API.messages.images(conversationId)}`;
    const form = new FormData();
    form.append('file', file);

    return this.httpClient
      .post<MessageDto>(url, form, {
        reportProgress: true,
        observe: 'events',
        withCredentials: true,
      })
      .pipe(
        map((event): ImageSendEvent | null => {
          switch (event.type) {
            case HttpEventType.UploadProgress:
              return {
                kind: 'progress',
                progress: event.total ? Math.round((event.loaded / event.total) * 100) : 0,
              };
            case HttpEventType.Response:
              return { kind: 'done', message: event.body as MessageDto };
            default:
              return null;
          }
        }),
        filter((e): e is ImageSendEvent => e !== null),
      );
  }

  public markRead(conversationId: number): Observable<MarkReadResult> {
    return this.httpPost<MarkReadResult>(API.messages.read(conversationId));
  }

  public unreadCount(): Observable<UnreadCountResult> {
    return this.httpGet<UnreadCountResult>(API.messages.unreadCount);
  }
}
