import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminUserConversationsPanel } from './admin-user-conversations-panel';
import { commonTestProviders } from '../../../../../../testing/test-setup';
import {
  AdminConversationMessageItem,
  AdminUserConversationItem,
} from '../../../../../models/admin/admin-moderation.model';

function makeConversation(over: Partial<AdminUserConversationItem> = {}): AdminUserConversationItem {
  return {
    conversationId: 7,
    otherParticipantId: 99,
    otherParticipantUsername: 'other',
    otherParticipantSlug: 'other',
    lastMessageBody: 'hi',
    lastMessageAt: '2026-01-01T00:00:00Z',
    messageCount: 3,
    ...over,
  };
}

function makeConvoMessage(over: Partial<AdminConversationMessageItem> = {}): AdminConversationMessageItem {
  return {
    id: 1,
    senderId: 42,
    type: 'text',
    body: 'hi',
    createdAt: '2026-01-01T00:00:00Z',
    ...over,
  };
}

describe('AdminUserConversationsPanel', () => {
  function build(): { fixture: ComponentFixture<AdminUserConversationsPanel>; c: AdminUserConversationsPanel } {
    TestBed.configureTestingModule({
      imports: [AdminUserConversationsPanel],
      providers: [...commonTestProviders()],
    });
    const fixture = TestBed.createComponent(AdminUserConversationsPanel);
    fixture.componentRef.setInput('conversations', [makeConversation()]);
    fixture.componentRef.setInput('userId', 42);
    return { fixture, c: fixture.componentInstance };
  }

  afterEach(() => TestBed.resetTestingModule());

  it('isOwnMessage oriente la bulle selon l utilisateur inspecté', () => {
    const { c } = build();
    expect(c.isOwnMessage(makeConvoMessage({ senderId: 42 }))).toBeTrue();
    expect(c.isOwnMessage(makeConvoMessage({ senderId: 99 }))).toBeFalse();
  });

  it('computeds de pagination des conversations et des messages', () => {
    const { fixture, c } = build();
    fixture.componentRef.setInput('total', 0);
    expect(c.rangeFrom()).toBe(0);
    expect(c.totalPages()).toBe(1);
    fixture.componentRef.setInput('total', 45);
    fixture.componentRef.setInput('page', 2);
    expect(c.totalPages()).toBe(3);
    expect(c.rangeFrom()).toBe(21);
    expect(c.rangeTo()).toBe(40);

    fixture.componentRef.setInput('messagesTotal', 90);
    expect(c.messagesTotalPages()).toBe(3); // pageSize messages = 30
  });

  it('relaye ouverture/fermeture et pagination en outputs', () => {
    const { c } = build();
    const opened: AdminUserConversationItem[] = [];
    let closed = 0;
    const pages: number[] = [];
    const msgPages: number[] = [];
    c.conversationOpen.subscribe((convo) => opened.push(convo));
    c.conversationClose.subscribe(() => closed++);
    c.pageChange.subscribe((p) => pages.push(p));
    c.messagesPageChange.subscribe((p) => msgPages.push(p));

    const convo = makeConversation();
    c.conversationOpen.emit(convo);
    c.conversationClose.emit();
    c.pageChange.emit(2);
    c.messagesPageChange.emit(3);

    expect(opened).toEqual([convo]);
    expect(closed).toBe(1);
    expect(pages).toEqual([2]);
    expect(msgPages).toEqual([3]);
  });

  it('imageThumb : null hors image, loading par défaut, état du parent sinon', () => {
    const { fixture, c } = build();
    expect(c.imageThumb(makeConvoMessage())).toBeNull(); // texte
    expect(c.imageThumb(makeConvoMessage({ type: 'image' }))).toBeNull(); // sans imagePath

    const msg = makeConvoMessage({ type: 'image', imagePath: 'uploads/users/42/messages/7/p.webp' });
    expect(c.imageThumb(msg)).toEqual({ status: 'loading' });

    fixture.componentRef.setInput('thumbs', { [msg.imagePath!]: { status: 'ok', url: 'blob:1' } });
    expect(c.imageThumb(msg)).toEqual({ status: 'ok', url: 'blob:1' });
  });
});
