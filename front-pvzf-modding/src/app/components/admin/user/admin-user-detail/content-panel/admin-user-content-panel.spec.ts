import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminUserContentPanel } from './admin-user-content-panel';
import { commonTestProviders } from '../../../../../../testing/test-setup';
import { LanguageService } from '../../../../../services/core/language';
import { UserContentItem } from '../../../../../models/admin/admin-user-content.model';

function makeContent(over: Partial<UserContentItem> = {}): UserContentItem {
  return {
    type: 'topic',
    id: 1,
    title: 'Topic',
    excerpt: 'excerpt',
    createdAt: '2026-01-01T00:00:00Z',
    isDeleted: false,
    topicSlug: 'topic-slug',
    ...over,
  };
}

describe('AdminUserContentPanel', () => {
  function build(): { fixture: ComponentFixture<AdminUserContentPanel>; c: AdminUserContentPanel } {
    TestBed.configureTestingModule({
      imports: [AdminUserContentPanel],
      providers: [
        ...commonTestProviders(),
        { provide: LanguageService, useValue: { current: () => 'en' } },
      ],
    });
    const fixture = TestBed.createComponent(AdminUserContentPanel);
    fixture.componentRef.setInput('items', [makeContent()]);
    return { fixture, c: fixture.componentInstance };
  }

  afterEach(() => TestBed.resetTestingModule());

  it('itemKey et contentLinkFor produisent clé et lien forum', () => {
    const { c } = build();
    const topic = makeContent({ type: 'topic', id: 5, topicSlug: 's' });
    expect(c.itemKey(topic)).toBe('topic:5');
    expect(c.contentLinkFor(topic)).toEqual(['/', 'en', 'forum', 's']);
    expect(c.contentLinkFor(makeContent({ type: 'comment', id: 6, topicSlug: 's' }))).toEqual(['/', 'en', 'forum', 's']);
    expect(c.contentLinkFor(makeContent({ topicSlug: null }))).toBeNull();
  });

  it('computeds de pagination (totalPages / rangeFrom / rangeTo)', () => {
    const { fixture, c } = build();
    fixture.componentRef.setInput('total', 0);
    expect(c.rangeFrom()).toBe(0);
    expect(c.totalPages()).toBe(1);
    fixture.componentRef.setInput('total', 45);
    fixture.componentRef.setInput('page', 2);
    expect(c.totalPages()).toBe(3);
    expect(c.rangeFrom()).toBe(21);
    expect(c.rangeTo()).toBe(40);
  });

  it('relaye pagination et suppressions en outputs', () => {
    const { c } = build();
    const pages: number[] = [];
    const requested: UserContentItem[] = [];
    const confirmed: UserContentItem[] = [];
    let cancelled = 0;
    c.pageChange.subscribe((p) => pages.push(p));
    c.deleteRequest.subscribe((i) => requested.push(i));
    c.deleteConfirm.subscribe((i) => confirmed.push(i));
    c.deleteCancel.subscribe(() => cancelled++);

    const item = makeContent({ id: 9 });
    c.pageChange.emit(2);
    c.deleteRequest.emit(item);
    c.deleteConfirm.emit(item);
    c.deleteCancel.emit();

    expect(pages).toEqual([2]);
    expect(requested).toEqual([item]);
    expect(confirmed).toEqual([item]);
    expect(cancelled).toBe(1);
  });
});
