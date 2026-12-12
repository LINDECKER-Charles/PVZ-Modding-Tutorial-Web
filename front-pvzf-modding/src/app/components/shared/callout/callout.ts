import {
  ChangeDetectionStrategy,
  Component,
  Input,
  computed,
  inject,
  signal,
} from '@angular/core';
import { SafeHtml } from '@angular/platform-browser';
import { TranslateModule } from '@ngx-translate/core';

import { MarkdownService } from '../../../services/forum/markdown.service';
import {
  CalloutVariant,
  getCalloutVariant,
} from '../../../models/tutorial/callout-catalog';
import { spriteAvif, spriteWebp } from '../../../services/utils/sprite-derivatives';
import { InnerHtmlDirective } from '../../../directives/inner-html.directive';

export type CalloutMode = 'rich' | 'compact';

/**
 * Composant pivot du « Lot C » : rend une variante de callout selon l'anatomie
 * partagée (pastille/mascotte + tone tag + heading + corps Markdown).
 *
 * - `rich`    : version complète (mascotte 64-96px ou pastille icône, heading,
 *               corps Markdown assaini via MarkdownService).
 * - `compact` : pastille + nom + tone uniquement (palette / aperçu vitrine).
 *
 * Couleurs strictement issues des tokens charte (`--co-*`), résolues depuis le
 * catalogue. Aucun texte en dur : tout passe par i18n. Les images décoratives
 * portent `alt=""`. États distingués par icône + libellé (jamais la couleur
 * seule). `prefers-reduced-motion` respecté côté CSS.
 */
@Component({
  selector: 'app-callout',
  standalone: true,
  imports: [TranslateModule, InnerHtmlDirective],
  templateUrl: './callout.html',
  styleUrl: './callout.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CalloutComponent {
  private readonly md = inject(MarkdownService);

  /** Variante : id (allowlist) ou entrée de catalogue complète. */
  @Input({ required: true }) set variant(value: string | CalloutVariant) {
    const resolved = typeof value === 'string' ? getCalloutVariant(value) : value;
    this.variantSignal.set(resolved ?? null);
  }

  /** Override du heading par défaut (texte déjà résolu). */
  @Input() set heading(value: string | null | undefined) {
    this.headingSignal.set(value?.trim() || null);
  }

  /** Corps Markdown (rendu uniquement en mode `rich`). */
  @Input() set bodyMarkdown(value: string | null | undefined) {
    this.bodySignal.set(value ?? '');
  }

  @Input() set mode(value: CalloutMode) {
    this.modeSignal.set(value === 'compact' ? 'compact' : 'rich');
  }

  private readonly variantSignal = signal<CalloutVariant | null>(null);
  private readonly headingSignal = signal<string | null>(null);
  private readonly bodySignal = signal<string>('');
  private readonly modeSignal = signal<CalloutMode>('rich');

  protected readonly entry = this.variantSignal.asReadonly();
  protected readonly compact = computed(() => this.modeSignal() === 'compact');

  /** Vraie mascotte affichée plein cadre (mode rich + kind mascot). */
  protected readonly showMascot = computed(() => {
    const e = this.variantSignal();
    return !this.compact() && e?.kind === 'mascot';
  });

  protected readonly mascotSrc = computed(() => {
    const e = this.variantSignal();
    return e?.mascotImage ?? e?.icon ?? '';
  });
  protected readonly mascotAvif = computed(() => spriteAvif(this.mascotSrc()));
  protected readonly mascotWebp = computed(() => spriteWebp(this.mascotSrc()));

  /** Dérivés optimisés de la pastille icône (variante non-mascotte). */
  protected readonly iconAvif = computed(() => spriteAvif(this.variantSignal()?.icon));
  protected readonly iconWebp = computed(() => spriteWebp(this.variantSignal()?.icon));

  /** Heading effectif : override saisi, sinon clé i18n du heading par défaut. */
  protected readonly headingOverride = this.headingSignal.asReadonly();

  protected readonly bodyHtml = computed(() => {
    if (this.compact()) return '';
    return this.md.renderTrusted(this.bodySignal());
  });

  /** Inline style : injecte le triplet de couleurs charte de la variante. */
  protected readonly styleVars = computed<Record<string, string>>(() => {
    const e = this.variantSignal();
    if (!e) return {};
    const vars: Record<string, string> = {
      '--co-accent': `var(${e.accentVar})`,
      '--co-bg': `var(${e.bgVar})`,
      '--co-border': `var(${e.borderVar})`,
    };
    return vars;
  });
}
