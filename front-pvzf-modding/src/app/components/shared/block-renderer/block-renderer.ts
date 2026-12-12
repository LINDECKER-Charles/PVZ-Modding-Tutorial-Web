import {
  ChangeDetectionStrategy,
  Component,
  Input,
  computed,
  inject,
  signal,
} from '@angular/core';
import { SafeHtml } from '@angular/platform-browser';

import { MarkdownService } from '../../../services/forum/markdown.service';
import { ContentBlock } from '../../../models/tutorial/tutorial.model';
import { CodeBlockComponent } from '../code-block/code-block';
import { VideoEmbedComponent } from '../video-embed/video-embed';
import { CalloutComponent } from '../callout/callout';
import { MediaImageComponent } from '../media-image/media-image';
import { MediaGalleryComponent } from '../media-gallery/media-gallery';
import { MediaCompareComponent } from '../media-compare/media-compare';
import { InnerHtmlDirective } from '../../../directives/inner-html.directive';

/**
 * Rend une liste ordonnée de `ContentBlock` exactement comme la leçon publiée.
 * Partagé entre la page de lecture et l'aperçu live de l'éditeur : garantit que
 * « éditeur == sortie de lecture ».
 */
@Component({
  selector: 'app-block-renderer',
  standalone: true,
  imports: [
    CodeBlockComponent,
    VideoEmbedComponent,
    CalloutComponent,
    MediaImageComponent,
    MediaGalleryComponent,
    MediaCompareComponent,
    InnerHtmlDirective,
  ],
  templateUrl: './block-renderer.html',
  styleUrl: './block-renderer.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlockRendererComponent {
  private readonly md = inject(MarkdownService);

  @Input({ required: true }) set blocks(value: ContentBlock[]) {
    this.blocksSignal.set(value ?? []);
  }

  private readonly blocksSignal = signal<ContentBlock[]>([]);

  protected readonly ordered = computed(() =>
    [...this.blocksSignal()].sort((a, b) => a.order - b.order),
  );

  protected renderMarkdown(markdown: string | undefined): SafeHtml {
    return this.md.renderTrusted(markdown);
  }
}
