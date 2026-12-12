import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  Input,
  computed,
  inject,
  signal,
} from '@angular/core';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { MarkdownService } from '../../../services/forum/markdown.service';
import { PvzfSpriteComponent } from '../pvzf-sprite/pvzf-sprite';
import { InnerHtmlDirective } from '../../../directives/inner-html.directive';

/**
 * Bloc de code réutilisable au style « bois sombre » de la charte PvZ.
 * Affiche le label de langage, un nom de fichier optionnel et un bouton « Copier »
 * (feedback i18n via aria-live). Coloration syntaxique déléguée au MarkdownService
 * (Prism, sans wrapper) pour rester cohérent avec le rendu Markdown et les snippets.
 */
@Component({
  selector: 'app-code-block',
  standalone: true,
  imports: [TranslateModule, PvzfSpriteComponent, InnerHtmlDirective],
  templateUrl: './code-block.html',
  styleUrl: './code-block.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CodeBlockComponent {
  private readonly markdown = inject(MarkdownService);
  private readonly t = inject(TranslateService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly destroyRef = inject(DestroyRef);

  @Input({ required: true }) set code(value: string) {
    this.codeSignal.set(value ?? '');
  }
  @Input() set language(value: string | null | undefined) {
    this.languageSignal.set(value || 'plaintext');
  }
  @Input() fileName: string | null = null;

  private readonly codeSignal = signal<string>('');
  private readonly languageSignal = signal<string>('plaintext');

  protected readonly lang = computed(() => this.languageSignal());
  protected readonly highlighted = computed(() =>
    this.markdown.highlightCode(this.codeSignal(), this.languageSignal()),
  );

  protected readonly copied = signal<boolean>(false);
  protected readonly copyStatus = signal<string>('');

  private copyResetTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => {
      if (this.copyResetTimer) clearTimeout(this.copyResetTimer);
    });
  }

  protected async copy(): Promise<void> {
    if (typeof navigator === 'undefined' || !navigator.clipboard) {
      this.copyStatus.set(this.t.instant('shared.codeBlock.copyUnsupported'));
      return;
    }

    try {
      await navigator.clipboard.writeText(this.codeSignal());
      this.copied.set(true);
      this.copyStatus.set(this.t.instant('shared.codeBlock.copiedStatus'));

      if (this.copyResetTimer) clearTimeout(this.copyResetTimer);
      this.copyResetTimer = setTimeout(() => {
        this.copied.set(false);
        this.copyStatus.set('');
        this.cdr.markForCheck();
      }, 2000);
    } catch {
      this.copyStatus.set(this.t.instant('shared.codeBlock.copyFailed'));
    } finally {
      this.cdr.markForCheck();
    }
  }
}
