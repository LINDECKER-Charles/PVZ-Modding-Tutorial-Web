import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { BlockRendererComponent } from './block-renderer';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { ContentBlock } from '../../../models/tutorial/tutorial.model';

describe('BlockRendererComponent', () => {
  let fixture: ComponentFixture<BlockRendererComponent>;
  let c: BlockRendererComponent;
  let md: jasmine.SpyObj<MarkdownService>;

  function set(blocks: ContentBlock[]) {
    fixture.componentRef.setInput('blocks', blocks);
    fixture.detectChanges();
  }

  beforeEach(async () => {
    md = jasmine.createSpyObj<MarkdownService>('MarkdownService', ['renderTrusted', 'highlightCode']);
    md.renderTrusted.and.callFake((s: string | null | undefined) => `<p>${s ?? ''}</p>`);
    md.highlightCode.and.returnValue('hl');

    await TestBed.configureTestingModule({
      imports: [BlockRendererComponent, TranslateModule.forRoot()],
      providers: [{ provide: MarkdownService, useValue: md }],
    }).compileComponents();
    fixture = TestBed.createComponent(BlockRendererComponent);
    c = fixture.componentInstance;
  });

  it('trie les blocs par order', () => {
    set([
      { id: 1, order: 2, type: 'markdown', markdown: 'b' },
      { id: 2, order: 1, type: 'markdown', markdown: 'a' },
    ]);
    expect(c['ordered']().map((b: ContentBlock) => b.id)).toEqual([2, 1]);
  });

  it('renderMarkdown délègue au MarkdownService', () => {
    set([]);
    expect(c['renderMarkdown']('hi')).toBe('<p>hi</p>');
    expect(md.renderTrusted).toHaveBeenCalledWith('hi');
  });

  it('blocks null -> liste vide', () => {
    fixture.componentRef.setInput('blocks', null as never);
    fixture.detectChanges();
    expect(c['ordered']()).toEqual([]);
  });

  it('rend les différents types de blocs', () => {
    set([
      { id: 1, order: 0, type: 'markdown', markdown: 'm' },
      { id: 2, order: 1, type: 'code', code: 'x', language: 'ts' },
      { id: 3, order: 2, type: 'callout', calloutVariant: 'tip', markdown: 'c' },
      { id: 4, order: 3, type: 'image', images: [{ url: 'a.webp' }] },
      { id: 5, order: 4, type: 'gallery', images: [{ url: 'b.webp' }] },
      { id: 6, order: 5, type: 'compare', compare: { beforeUrl: 'x', afterUrl: 'y' } },
    ]);
    const html = fixture.nativeElement as HTMLElement;
    expect(html.querySelector('.block-markdown')).not.toBeNull();
    expect(html.querySelector('app-code-block')).not.toBeNull();
    expect(html.querySelector('app-callout')).not.toBeNull();
    expect(html.querySelector('app-media-image')).not.toBeNull();
    expect(html.querySelector('app-media-gallery')).not.toBeNull();
    expect(html.querySelector('app-media-compare')).not.toBeNull();
  });
});
