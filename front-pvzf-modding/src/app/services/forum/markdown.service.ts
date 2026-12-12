import { inject, Injectable, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import DOMPurify from 'dompurify';
import MarkdownIt from 'markdown-it';
import './prism-manual';
import Prism from 'prismjs';

import { resolveMediaUrl } from '../utils/media-url';

// Prism est du JS pur : importer les grammaires augmente l'objet `Prism` global
// et fonctionne aussi côté serveur (aucune dépendance au DOM ici).
// `prism-clike` est la base requise par csharp/cpp/etc., il doit être chargé en premier.
import 'prismjs/components/prism-clike';
import 'prismjs/components/prism-c';
import 'prismjs/components/prism-csharp';
import 'prismjs/components/prism-cpp';
import 'prismjs/components/prism-lua';
import 'prismjs/components/prism-python';
import 'prismjs/components/prism-javascript';
import 'prismjs/components/prism-typescript';
import 'prismjs/components/prism-json';
import 'prismjs/components/prism-markup';
import 'prismjs/components/prism-bash';
import 'prismjs/components/prism-glsl';
import 'prismjs/components/prism-hlsl';

/**
 * Rendu Markdown sécurisé pour le forum.
 *
 * Contrat : « Markdown in / HTML sûr out ».
 * - `markdown-it` configuré avec `html: false` : aucun HTML brut inline n'est interprété.
 * - Sanitization DOMPurify côté navigateur uniquement (DOMPurify et le DOM ne sont
 *   pas disponibles au rendu SSR -> gate via `isPlatformBrowser`).
 */
@Injectable({ providedIn: 'root' })
export class MarkdownService {
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private readonly sanitizer = inject(DomSanitizer);
  private readonly md: MarkdownIt;

  /** Le hook DOMPurify (réécriture des liens) ne doit être enregistré qu'une fois. */
  private hookRegistered = false;

  constructor() {
    this.md = new MarkdownIt({
      html: false, // crucial : pas de HTML brut inline -> bloque l'injection de balises
      linkify: true,
      breaks: false,
      highlight: (str, lang): string => this.renderCodeBlock(str, lang),
    });

    this.absolutizeMediaSrc();
    this.markExternalLinks();
  }

  /**
   * Liens externes (href absolu http/https) : `target="_blank"` et `rel="nofollow noopener
   * noreferrer"` posés par markdown-it, donc identiques au rendu serveur et navigateur ; le hook
   * DOMPurify ne fait plus que les confirmer. Posés côté navigateur seulement, ils rendaient le
   * HTML client différent du HTML serveur, et l'hydratation reconstruisait tout corps contenant
   * un lien.
   */
  private markExternalLinks(): void {
    const defaultLinkOpen =
      this.md.renderer.rules['link_open'] ??
      ((tokens, idx, options, _env, self) => self.renderToken(tokens, idx, options));

    this.md.renderer.rules['link_open'] = (tokens, idx, options, env, self) => {
      const token = tokens[idx];
      if (/^https?:\/\//i.test(token.attrGet('href') ?? '')) {
        token.attrSet('target', '_blank');
        token.attrSet('rel', 'nofollow noopener noreferrer');
      }
      return defaultLinkOpen(tokens, idx, options, env, self);
    };
  }

  /**
   * Les images uploadées (forum-media) sont stockées dans le markdown sous forme de
   * chemin RELATIF (`uploads/forum-media/x.webp`) — portable entre environnements.
   * À l'affichage, ce chemin doit être résolu vers l'origine qui sert les médias
   * (`environment.apiUrl`), faute de quoi le navigateur le résout relativement à la
   * route courante du front (origine ≠ back en dev) → 404 silencieux.
   *
   * Hook au niveau du renderer markdown-it : s'applique côté SSR ET navigateur, et
   * la sortie absolue est ensuite validée par DOMPurify.
   */
  private absolutizeMediaSrc(): void {
    const defaultImage =
      this.md.renderer.rules.image ??
      ((tokens, idx, options, _env, self) => self.renderToken(tokens, idx, options));

    this.md.renderer.rules.image = (tokens, idx, options, env, self) => {
      const token = tokens[idx];
      const srcIndex = token.attrIndex('src');
      if (srcIndex >= 0 && token.attrs) {
        token.attrs[srcIndex][1] = resolveMediaUrl(token.attrs[srcIndex][1]);
      }
      // Perf SEO (feature 09) : les images de contenu sont sous la ligne de
      // flottaison -> chargement différé, décodage asynchrone.
      token.attrSet('loading', 'lazy');
      token.attrSet('decoding', 'async');
      return defaultImage(tokens, idx, options, env, self);
    };
  }

  /**
   * Rend un corps Markdown en HTML sûr, prêt à être injecté via `[innerHTML]`.
   * Côté serveur, le HTML brut est déjà neutralisé par `html: false` + `validateLink`
   * de markdown-it (qui bloque notamment les URLs `javascript:`).
   */
  render(markdown: string | null | undefined): string {
    if (!markdown) {
      return '';
    }

    const html = this.md.render(markdown);

    if (!this.isBrowser) {
      return html;
    }

    this.ensureLinkHook();

    return DOMPurify.sanitize(html, {
      ADD_ATTR: ['target', 'rel', 'class'],
      ALLOW_DATA_ATTR: false,
    });
  }

  /**
   * Variante destinée au binding `[innerHTML]`. Le HTML produit par {@link render}
   * est déjà sûr (DOMPurify en navigateur, `html:false` côté SSR) ; on le marque
   * `SafeHtml` pour court-circuiter la sanitization d'Angular, dont l'allow-list
   * retire sinon les attributs `loading`/`decoding` posés sur les images (optim
   * lazy-load / anti-CLS de la feature 09) et déclenche un warning « stripped ».
   */
  renderTrusted(markdown: string | null | undefined): SafeHtml {
    return this.sanitizer.bypassSecurityTrustHtml(this.render(markdown));
  }

  /**
   * Textes des titres de niveau `level` d'un corps Markdown, dans l'ordre du rendu : ce que
   * `textContent` donnera sur les `<hN>` produits par {@link render}, sans passer par le DOM.
   */
  headingTexts(markdown: string | null | undefined, level = 2): string[] {
    if (!markdown) {
      return [];
    }

    const tag = `h${level}`;
    const tokens = this.md.parse(markdown, {});
    const texts: string[] = [];

    for (let i = 0; i < tokens.length - 1; i++) {
      if (tokens[i].type !== 'heading_open' || tokens[i].tag !== tag) continue;
      const inline = tokens[i + 1].children ?? [];
      texts.push(
        inline
          .filter((child) => child.type === 'text' || child.type === 'code_inline')
          .map((child) => child.content)
          .join(''),
      );
    }

    return texts;
  }

  /**
   * Coloration syntaxique d'un extrait de code structuré (`CodeSnippet`).
   * Retourne uniquement le HTML interne du `<code>` (tokens Prism ou code échappé),
   * sans wrapper `<pre>` — la mise en forme est laissée au composant.
   */
  highlightCode(code: string, language: string): string {
    const grammar = Prism.languages[language];

    if (language && grammar) {
      return Prism.highlight(code, grammar, language);
    }

    return this.escape(code);
  }

  /** Callback `highlight` de markdown-it : produit le bloc `<pre><code>` complet. */
  private renderCodeBlock(code: string, lang: string): string {
    const grammar = lang ? Prism.languages[lang] : undefined;
    const cls = grammar ? `language-${lang}` : 'language-none';
    const inner = grammar ? Prism.highlight(code, grammar, lang) : this.md.utils.escapeHtml(code);

    // tabindex : bloc défilable horizontalement, atteignable au clavier.
    return `<pre class="${cls}" tabindex="0"><code class="${cls}">${inner}</code></pre>`;
  }

  /**
   * Force `target="_blank"` + `rel="nofollow noopener noreferrer"` sur les liens
   * externes (href absolu http/https). Les ancres internes (#, /) sont laissées intactes.
   */
  private ensureLinkHook(): void {
    if (this.hookRegistered) {
      return;
    }

    DOMPurify.addHook('afterSanitizeAttributes', (node) => {
      if (!(node instanceof HTMLAnchorElement)) {
        return;
      }

      const href = node.getAttribute('href');

      if (href && /^https?:\/\//i.test(href)) {
        node.setAttribute('target', '_blank');
        node.setAttribute('rel', 'nofollow noopener noreferrer');
      }
    });

    this.hookRegistered = true;
  }

  /** Échappement HTML minimal pour les langages inconnus de Prism. */
  private escape(str: string): string {
    return str
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }
}
