import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

import { LanguageService } from '../../../services/core/language';
import { LanguageDto, NATIVE_NAMES, SUPPORTED_LANGUAGES } from '../../../models/i18n/i18n.model';
import { SelectComponent } from '../../shared/select/select.component';
import { SelectOption } from '../../shared/select/select.model';
import { languageOptions } from '../../shared/select/select-options';

@Component({
  selector: 'app-language-switcher',
  standalone: true,
  imports: [TranslateModule, SelectComponent],
  templateUrl: './language-switcher.component.html',
  styleUrl: './language-switcher.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LanguageSwitcherComponent {

  private readonly language = inject(LanguageService);

  public readonly current = this.language.current;

  /** Langues du backend si disponibles, sinon repli statique (noms natifs). */
  public readonly languages = computed<LanguageDto[]>(() => {
    const fromApi = this.language.languages();
    if (fromApi.length > 0) return fromApi;
    return SUPPORTED_LANGUAGES.map((code) => ({
      code,
      nativeName: NATIVE_NAMES[code] ?? code,
      englishName: code,
    }));
  });

  public readonly options = computed<SelectOption<string>[]>(() => languageOptions(this.languages()));

  public onSelect(code: string): void {
    this.language.setLanguage(code);
  }
}
