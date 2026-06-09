import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { LanguageService } from '../../../services/core/language';
import { localizeCommands } from '../../../pipes/loc-link.pipe';
import { ContentTranslation } from '../../../models/tutorial/tutorial.model';
import { NATIVE_NAMES } from '../../../models/i18n/i18n.model';
import { IconComponent } from '../icon/icon.component';

/** Type de contenu : détermine la route de destination des variantes. */
export type TranslatableContentType = 'lesson' | 'topic' | 'module';

interface SwitcherLink {
  language: string;
  label: string;
  routerLink: unknown[];
  active: boolean;
}

/**
 * Sélecteur de langue d'un contenu (leçon / topic / module) + bannière
 * « pas encore traduit ». Réutilisable sur les pages de détail :
 *  - liste les variantes du groupe de traductions (libellé natif) + la langue
 *    courante du contenu, marquée active ;
 *  - quand la langue d'UI diffère de celle du contenu ET qu'aucune variante
 *    n'existe dans cette langue d'UI, affiche une bannière discrète indiquant la
 *    langue affichée et les langues disponibles ;
 *  - si une variante existe dans la langue d'UI, propose un lien « Voir en … ».
 */
@Component({
  selector: 'app-translation-switcher',
  standalone: true,
  imports: [RouterLink, TranslateModule, IconComponent],
  templateUrl: './translation-switcher.html',
  styleUrl: './translation-switcher.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TranslationSwitcherComponent {

  private readonly languageService = inject(LanguageService);

  /** Langue (BCP-47) du contenu affiché. */
  public readonly contentLanguage = input.required<string>();
  /** Slug du contenu affiché (pour son propre lien actif). */
  public readonly contentSlug = input.required<string>();
  /** Autres variantes publiées du groupe (self exclu). */
  public readonly translations = input<ContentTranslation[]>([]);
  /** Type de contenu : pilote la construction de la route. */
  public readonly contentType = input.required<TranslatableContentType>();

  /** Langue d'interface courante (réactive). */
  protected readonly uiLanguage = computed(() => this.languageService.current());

  protected nativeName(language: string): string {
    return NATIVE_NAMES[language] ?? language;
  }

  /** Tous les liens (contenu courant + variantes), triés par libellé natif. */
  protected readonly links = computed<SwitcherLink[]>(() => {
    const selfSlug = this.contentSlug();
    const selfLang = this.contentLanguage();
    const type = this.contentType();

    const entries: ContentTranslation[] = [
      { language: selfLang, slug: selfSlug, title: '' },
      ...this.translations(),
    ];

    return entries
      .map<SwitcherLink>((t) => ({
        language: t.language,
        label: this.nativeName(t.language),
        routerLink: this.routeFor(type, t.slug),
        active: t.language === selfLang,
      }))
      .sort((a, b) => a.label.localeCompare(b.label));
  });

  /** Variante disponible dans la langue d'UI (hors langue du contenu courant). */
  protected readonly uiTranslation = computed<ContentTranslation | null>(() => {
    const ui = this.uiLanguage();
    if (ui === this.contentLanguage()) return null;
    return this.translations().find((t) => t.language === ui) ?? null;
  });

  /** Lien vers la variante en langue d'UI (si elle existe). */
  protected readonly uiTranslationLink = computed<unknown[] | null>(() => {
    const match = this.uiTranslation();
    return match ? this.routeFor(this.contentType(), match.slug) : null;
  });

  /**
   * Bannière « pas encore traduit » : la langue d'UI diffère de celle du contenu
   * et aucune variante n'existe dans la langue d'UI.
   */
  protected readonly showUntranslatedBanner = computed<boolean>(() =>
    this.uiLanguage() !== this.contentLanguage() && this.uiTranslation() === null,
  );

  /** Affiche le bloc de liens dès qu'il existe au moins une variante. */
  protected readonly hasSiblings = computed<boolean>(() => this.translations().length > 0);

  private routeFor(type: TranslatableContentType, slug: string): unknown[] {
    const lang = this.uiLanguage();
    switch (type) {
      case 'lesson':
        return localizeCommands(['/tutorial/lecon', slug], lang) as unknown[];
      case 'topic':
        return localizeCommands(['/forum', slug], lang) as unknown[];
      case 'module':
        return localizeCommands(['/tutorial/module', slug, 'edit'], lang) as unknown[];
    }
  }
}
