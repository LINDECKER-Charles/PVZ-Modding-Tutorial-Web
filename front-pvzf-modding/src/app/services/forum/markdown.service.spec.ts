import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID, SecurityContext } from '@angular/core';
import { DomSanitizer } from '@angular/platform-browser';

import { MarkdownService } from './markdown.service';
import { environment } from '../../../environments/environment';

describe('MarkdownService', () => {
  let service: MarkdownService;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(MarkdownService);
  });

  it('render : null/undefined/vide -> chaine vide', () => {
    expect(service.render(null)).toBe('');
    expect(service.render(undefined)).toBe('');
    expect(service.render('')).toBe('');
  });

  it('render : markdown de base -> HTML', () => {
    const html = service.render('# Titre\n\n**gras**');
    expect(html).toContain('<h1>Titre</h1>');
    expect(html).toContain('<strong>gras</strong>');
  });

  it('render : HTML brut inline neutralise (html:false)', () => {
    const html = service.render('Texte <script>alert(1)</script>');
    expect(html).not.toContain('<script>');
  });

  it('render : lien externe recoit target/rel via hook DOMPurify', () => {
    const html = service.render('[ext](https://example.com)');
    expect(html).toContain('target="_blank"');
    expect(html).toContain('rel="nofollow noopener noreferrer"');
  });

  it('render : liens externes marqués dès le rendu serveur, HTML identique au navigateur', () => {
    const source = '[doc](https://example.com/a) puis https://github.com/pardeike/Harmony et [interne](/fr/forum)';
    const browserHtml = service.render(source);

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [{ provide: PLATFORM_ID, useValue: 'server' }] });
    const serverHtml = TestBed.inject(MarkdownService).render(source);

    expect(serverHtml).toContain('<a href="https://example.com/a" target="_blank" rel="nofollow noopener noreferrer">');
    expect(serverHtml).toContain('<a href="/fr/forum">');
    const parsed = (html: string): string => {
      const probe = document.createElement('template');
      probe.innerHTML = html;
      return probe.innerHTML;
    };
    expect(parsed(serverHtml)).toBe(parsed(browserHtml));
  });

  it('render : ancre interne non alteree (pas de target)', () => {
    const html = service.render('[in](/forum)');
    expect(html).not.toContain('target="_blank"');
  });

  it('render : image relative uploads/ absolutisee vers apiUrl', () => {
    const html = service.render('![a](uploads/forum-media/x.webp)');
    expect(html).toContain(`${environment.apiUrl}/uploads/forum-media/x.webp`);
  });

  it('render : image absolue/data laissee intacte', () => {
    const html = service.render('![a](https://cdn/x.png)');
    expect(html).toContain('https://cdn/x.png');
  });

  it('render : bloc de code avec langage connu -> classe language-*', () => {
    const html = service.render('```json\n{"a":1}\n```');
    expect(html).toContain('language-json');
  });

  it('render : bloc de code atteignable au clavier, sans surlignage automatique de Prism', () => {
    expect(service.render('```csharp\nint x = 1;\n```')).toContain('<pre class="language-csharp" tabindex="0">');
    expect((globalThis as { Prism?: { manual?: boolean } }).Prism?.manual).toBeTrue();
  });

  it('render : bloc de code langage inconnu -> language-none, contenu echappe', () => {
    const html = service.render('```\n<x>\n```');
    expect(html).toContain('language-none');
    expect(html).toContain('&lt;x&gt;');
  });

  it('renderTrusted : SafeHtml marqué de confiance (échappe la re-sanitization Angular)', () => {
    const sanitizer = TestBed.inject(DomSanitizer);
    const safe = service.renderTrusted('![a](uploads/forum-media/x.webp)');
    // bypassSecurityTrustHtml -> sanitize() restitue le HTML tel quel, attributs perf conservés.
    const html = sanitizer.sanitize(SecurityContext.HTML, safe) ?? '';
    expect(html).toContain('loading="lazy"');
    expect(html).toContain('decoding="async"');
  });

  it('headingTexts : textes des h2 dans l ordre, formatage et code inline compris', () => {
    const md = '# Titre\n\n## Patcher `ProduceSun` avec **Harmony**\n\ntexte\n\n### Sous-titre\n\nSetext\n---\n\n## Tom &amp; Jerry';
    expect(service.headingTexts(md)).toEqual(['Patcher ProduceSun avec Harmony', 'Setext', 'Tom & Jerry']);
    expect(service.headingTexts(md, 3)).toEqual(['Sous-titre']);
    expect(service.headingTexts(null)).toEqual([]);
  });

  it('headingTexts : identique au textContent des h2 rendus', () => {
    const md = '## Lien [docs](https://example.com) et `code`\n\n## *Accent* é';
    const host = document.createElement('div');
    host.innerHTML = service.render(md);
    const rendered = Array.from(host.querySelectorAll('h2')).map((h) => h.textContent);
    expect(service.headingTexts(md)).toEqual(rendered as string[]);
  });

  it('highlightCode : langage connu -> tokens Prism', () => {
    const out = service.highlightCode('const a = 1;', 'javascript');
    expect(out).toContain('token');
  });

  it('highlightCode : langage inconnu -> echappement HTML', () => {
    const out = service.highlightCode('<a> & "b" \'c\'', 'zzz');
    expect(out).toBe('&lt;a&gt; &amp; &quot;b&quot; &#39;c&#39;');
  });
});
