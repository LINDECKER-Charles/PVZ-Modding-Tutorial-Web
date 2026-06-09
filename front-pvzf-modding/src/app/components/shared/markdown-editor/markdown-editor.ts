import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Input,
  OnInit,
  QueryList,
  ViewChild,
  ViewChildren,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { startWith } from 'rxjs';

import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { MarkdownService } from '../../../services/forum/markdown.service';

type EditorMode = 'write' | 'preview';

interface ToolbarAction {
  key: string;
  /** Glyphe court affiché dans le bouton. */
  glyph: string;
  /** `aria-label` + `title` explicites. */
  label: string;
  /** Raccourci affiché dans le `title` (ex: « Ctrl+B »). */
  shortcut?: string;
  run: () => void;
}

interface DocTemplate {
  key: string;
  label: string;
  body: string;
}

let nextEditorId = 0;

/**
 * Éditeur Markdown guidé et accessible, piloté par un `FormControl<string>`.
 *
 * - Barre d'outils (`role="toolbar"`, navigation flèches / roving tabindex) qui
 *   enveloppe la syntaxe autour de la sélection du `<textarea>`.
 * - Onglets « Écrire / Aperçu » (`tablist`) sur mobile ; vue côte-à-côte ≥ 48rem.
 * - Raccourcis clavier (Ctrl/Cmd + B/I/K/E/H) sans casser le navigateur.
 * - Aperçu alimenté par la sortie sanitizée de {@link MarkdownService}.
 *
 * Réutilisable hors forum (mini-cours du tutoriel, etc.).
 */
@Component({
  selector: 'app-markdown-editor',
  standalone: true,
  imports: [ReactiveFormsModule, TranslateModule],
  templateUrl: './markdown-editor.html',
  styleUrl: './markdown-editor.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MarkdownEditorComponent implements OnInit {
  private readonly markdown = inject(MarkdownService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly t = inject(TranslateService);

  @Input({ required: true }) control!: FormControl<string>;
  @Input() maxLength: number | null = null;
  @Input() placeholder = '';
  @Input() rows = 14;

  @ViewChild('textarea') private textareaRef?: ElementRef<HTMLTextAreaElement>;
  @ViewChildren('tbBtn') private toolbarButtons?: QueryList<ElementRef<HTMLButtonElement>>;

  private readonly uid = `mde-${nextEditorId++}`;
  protected readonly helpId = `${this.uid}-help`;
  protected readonly countId = `${this.uid}-count`;
  protected readonly writeTabId = `${this.uid}-tab-write`;
  protected readonly previewTabId = `${this.uid}-tab-preview`;
  protected readonly writePanelId = `${this.uid}-panel-write`;
  protected readonly previewPanelId = `${this.uid}-panel-preview`;

  protected readonly mode = signal<EditorMode>('write');
  protected readonly toolbarIndex = signal<number>(0);

  /** Valeur courante du contrôle, miroir réactif pour aperçu + compteur (OnPush). */
  private readonly value = signal<string>('');

  protected readonly previewHtml = computed(() => this.markdown.render(this.value()));
  protected readonly charCount = computed(() => this.value().length);

  protected get templates(): readonly DocTemplate[] {
    return [
      {
        key: 'question',
        label: this.t.instant('shared.markdownEditor.templateQuestion'),
        body: "## Contexte\n\n## Ce que j'ai essayé\n\n## Résultat attendu\n",
      },
      {
        key: 'tutorial',
        label: this.t.instant('shared.markdownEditor.templateTutorial'),
        body: '## Prérequis\n\n## Étapes\n\n1. \n\n## Résultat\n',
      },
    ];
  }

  protected get actions(): readonly ToolbarAction[] {
    return [
      { key: 'bold', glyph: 'B', label: this.t.instant('shared.markdownEditor.bold'), shortcut: 'Ctrl+B', run: () => this.wrap('**') },
      { key: 'italic', glyph: 'I', label: this.t.instant('shared.markdownEditor.italic'), shortcut: 'Ctrl+I', run: () => this.wrap('*') },
      { key: 'heading', glyph: 'H', label: this.t.instant('shared.markdownEditor.heading'), shortcut: 'Ctrl+H', run: () => this.prefixLines(() => '## ') },
      { key: 'quote', glyph: '❝', label: this.t.instant('shared.markdownEditor.quote'), run: () => this.prefixLines(() => '> ') },
      { key: 'code', glyph: '</>', label: this.t.instant('shared.markdownEditor.inlineCode'), shortcut: 'Ctrl+E', run: () => this.wrap('`') },
      { key: 'codeblock', glyph: '⌗', label: this.t.instant('shared.markdownEditor.codeBlock'), run: () => this.wrap('```\n', '\n```') },
      { key: 'ul', glyph: '•', label: this.t.instant('shared.markdownEditor.bulletList'), run: () => this.prefixLines(() => '- ') },
      { key: 'ol', glyph: '1.', label: this.t.instant('shared.markdownEditor.numberedList'), run: () => this.prefixLines((i) => `${i + 1}. `) },
      { key: 'link', glyph: '🔗', label: this.t.instant('shared.markdownEditor.link'), shortcut: 'Ctrl+K', run: () => this.wrap('[', '](url)') },
      { key: 'image', glyph: '🖼', label: this.t.instant('shared.markdownEditor.image'), run: () => this.wrap('![', '](url)') },
    ];
  }

  ngOnInit(): void {
    // `control` (required) est garanti assigné ici, en zone comme en zoneless —
    // contrairement à un `queueMicrotask` du constructeur dont l'ordonnancement
    // natif (zoneless) précède la pose des @Input et laissait le miroir vide.
    this.control.valueChanges
      .pipe(startWith(this.control.value), takeUntilDestroyed(this.destroyRef))
      .subscribe((v) => this.value.set(v ?? ''));
  }

  // --- Onglets ---------------------------------------------------------------

  protected setMode(mode: EditorMode): void {
    this.mode.set(mode);
  }

  // --- Barre d'outils : roving tabindex --------------------------------------

  protected onToolbarKeydown(event: KeyboardEvent): void {
    const count = this.actions.length;
    let next = this.toolbarIndex();

    switch (event.key) {
      case 'ArrowRight':
      case 'ArrowDown':
        next = (next + 1) % count;
        break;
      case 'ArrowLeft':
      case 'ArrowUp':
        next = (next - 1 + count) % count;
        break;
      case 'Home':
        next = 0;
        break;
      case 'End':
        next = count - 1;
        break;
      default:
        return;
    }

    event.preventDefault();
    this.toolbarIndex.set(next);
    this.toolbarButtons?.get(next)?.nativeElement.focus();
  }

  // --- Raccourcis clavier ----------------------------------------------------

  protected onTextareaKeydown(event: KeyboardEvent): void {
    if (!(event.ctrlKey || event.metaKey) || event.altKey) return;

    const action = this.shortcutFor(event.key.toLowerCase());
    if (!action) return;

    event.preventDefault();
    action.run();
  }

  private shortcutFor(key: string): ToolbarAction | undefined {
    const map: Record<string, string> = {
      b: 'bold',
      i: 'italic',
      h: 'heading',
      e: 'code',
      k: 'link',
    };
    const actionKey = map[key];
    return actionKey ? this.actions.find((a) => a.key === actionKey) : undefined;
  }

  // --- Insertion de syntaxe --------------------------------------------------

  /** Enveloppe la sélection avec `before` / `after` (par défaut symétrique). */
  private wrap(before: string, after: string = before): void {
    const ta = this.textareaRef?.nativeElement;
    if (!ta) return;

    const start = ta.selectionStart;
    const end = ta.selectionEnd;
    const value = this.control.value ?? '';
    const selected = value.slice(start, end);

    const next = value.slice(0, start) + before + selected + after + value.slice(end);
    this.commit(next);

    queueMicrotask(() => {
      ta.focus();
      ta.setSelectionRange(start + before.length, end + before.length);
    });
  }

  /** Préfixe chaque ligne de la sélection (titres, citations, listes). */
  private prefixLines(makePrefix: (lineIndex: number) => string): void {
    const ta = this.textareaRef?.nativeElement;
    if (!ta) return;

    const start = ta.selectionStart;
    const end = ta.selectionEnd;
    const value = this.control.value ?? '';

    const lineStart = value.lastIndexOf('\n', start - 1) + 1;
    const block = value.slice(lineStart, end);
    const transformed = block
      .split('\n')
      .map((line, i) => makePrefix(i) + line)
      .join('\n');

    const next = value.slice(0, lineStart) + transformed + value.slice(end);
    this.commit(next);

    const added = transformed.length - block.length;
    queueMicrotask(() => {
      ta.focus();
      ta.setSelectionRange(lineStart, end + added);
    });
  }

  protected applyTemplate(template: DocTemplate): void {
    const current = this.control.value ?? '';
    const next = current.trim().length === 0 ? template.body : `${current.replace(/\s*$/, '')}\n\n${template.body}`;
    this.commit(next);

    queueMicrotask(() => {
      const ta = this.textareaRef?.nativeElement;
      ta?.focus();
      ta?.setSelectionRange(next.length, next.length);
    });
  }

  private commit(next: string): void {
    this.control.setValue(next);
    this.control.markAsDirty();
    this.control.markAsTouched();
  }
}
