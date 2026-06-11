import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminUserMediaPanel } from './admin-user-media-panel';
import { commonTestProviders } from '../../../../../../testing/test-setup';
import { LanguageService } from '../../../../../services/core/language';
import { AdminUserMediaItem } from '../../../../../models/admin/admin-moderation.model';

function makeMedia(over: Partial<AdminUserMediaItem> = {}): AdminUserMediaItem {
  return {
    source: 'forum',
    url: 'http://img/1.png',
    path: 'uploads/forum-media/1.png',
    createdAt: '2026-01-01T00:00:00Z',
    resourceLink: 'topic-slug',
    ...over,
  };
}

describe('AdminUserMediaPanel', () => {
  function build(): { fixture: ComponentFixture<AdminUserMediaPanel>; c: AdminUserMediaPanel } {
    TestBed.configureTestingModule({
      imports: [AdminUserMediaPanel],
      providers: [
        ...commonTestProviders(),
        { provide: LanguageService, useValue: { current: () => 'en' } },
      ],
    });
    const fixture = TestBed.createComponent(AdminUserMediaPanel);
    fixture.componentRef.setInput('items', [makeMedia()]);
    return { fixture, c: fixture.componentInstance };
  }

  afterEach(() => TestBed.resetTestingModule());

  it('mediaLinkFor route selon la source', () => {
    const { c } = build();
    expect(c.mediaLinkFor(makeMedia({ source: 'forum', resourceLink: 's' }))).toEqual(['/', 'en', 'forum', 's']);
    expect(c.mediaLinkFor(makeMedia({ source: 'tutorial', resourceLink: 'l' }))).toEqual(['/', 'en', 'tutorial', 'lecon', 'l']);
    expect(c.mediaLinkFor(makeMedia({ source: 'avatar', resourceLink: 'x' }))).toBeNull();
    expect(c.mediaLinkFor(makeMedia({ resourceLink: null }))).toBeNull();
  });

  it('computeds de pagination de la galerie', () => {
    const { fixture, c } = build();
    fixture.componentRef.setInput('total', 0);
    expect(c.rangeFrom()).toBe(0);
    expect(c.totalPages()).toBe(1);
    fixture.componentRef.setInput('total', 45);
    fixture.componentRef.setInput('page', 3);
    expect(c.totalPages()).toBe(3);
    expect(c.rangeFrom()).toBe(41);
    expect(c.rangeTo()).toBe(45);
  });

  it('relaye la pagination en output', () => {
    const { c } = build();
    const pages: number[] = [];
    c.pageChange.subscribe((p) => pages.push(p));
    c.pageChange.emit(2);
    expect(pages).toEqual([2]);
  });

  it('thumb retourne l état chargé par le parent, sinon loading', () => {
    const { fixture, c } = build();
    const item = makeMedia();
    expect(c.thumb(item)).toEqual({ status: 'loading' });
    fixture.componentRef.setInput('thumbs', { [item.path]: { status: 'ok', url: 'blob:1' } });
    expect(c.thumb(item)).toEqual({ status: 'ok', url: 'blob:1' });
  });

  it('lightbox : ouverture gated sur vignette prête, fermeture remet à null', () => {
    const { fixture, c } = build();
    const item = makeMedia();

    // Vignette pas prête : no-op.
    c.openLightbox(item);
    expect(c.lightboxOpen()).toBeFalse();

    fixture.componentRef.setInput('thumbs', { [item.path]: { status: 'ok', url: 'blob:1' } });
    c.openLightbox(item);
    expect(c.lightboxOpen()).toBeTrue();
    expect(c.lightboxPath()).toBe(item.path);
    expect(c.lightboxUrl()).toBe('blob:1');

    c.closeLightbox();
    expect(c.lightboxOpen()).toBeFalse();
    expect(c.lightboxUrl()).toBeNull();
  });
});
