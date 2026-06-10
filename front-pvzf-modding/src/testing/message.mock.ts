import {
  ConversationDto,
  ConversationUser,
  IncomingMessagePayload,
  MessageDto,
} from '../app/models/user/message.model';

/** Fabrique d'interlocuteur, surchargeable par champ. */
export function makeConversationUser(over: Partial<ConversationUser> = {}): ConversationUser {
  return {
    id: 2,
    username: 'other',
    slug: 'other',
    role: 'USER',
    isOnline: false,
    lastSeenAt: null,
    ...over,
  };
}

/** Fabrique de conversation, surchargeable par champ. */
export function makeConversation(over: Partial<ConversationDto> = {}): ConversationDto {
  return {
    id: 1,
    otherUser: makeConversationUser(over.otherUser),
    lastMessageBody: 'hello',
    lastMessageAt: '2026-01-01T00:00:00.000Z',
    unreadCount: 0,
    updatedAt: '2026-01-01T00:00:00.000Z',
    ...over,
  };
}

/** Fabrique de message persistant, surchargeable par champ. */
export function makeMessage(over: Partial<MessageDto> = {}): MessageDto {
  return {
    id: 1,
    conversationId: 1,
    senderId: 2,
    type: 'text',
    body: 'hi',
    imageUrl: null,
    srcset: null,
    createdAt: '2026-01-01T00:00:00.000Z',
    readAt: null,
    ...over,
  };
}

/** Fabrique de payload temps réel, surchargeable par champ. */
export function makeIncoming(over: Partial<IncomingMessagePayload> = {}): IncomingMessagePayload {
  return {
    id: 10,
    conversationId: 1,
    senderId: 2,
    senderName: 'other',
    type: 'text',
    body: 'incoming',
    createdAt: '2026-01-02T00:00:00.000Z',
    ...over,
  };
}
