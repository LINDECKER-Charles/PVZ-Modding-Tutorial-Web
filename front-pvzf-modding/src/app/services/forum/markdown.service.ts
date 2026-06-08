import { inject, Injectable, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import DOMPurify from 'dompurify';
import MarkdownIt from 'markdown-it';
import Prism from 'prismjs';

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

    return `<pre class="${cls}"><code class="${cls}">${inner}</code></pre>`;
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
