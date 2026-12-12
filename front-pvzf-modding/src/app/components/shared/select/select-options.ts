import type { LanguageDto } from '../../../models/i18n/i18n.model';
import type { SelectOption } from './select.model';

/** Options dont le libellé est la clé i18n `${keyPrefix}${value}`. */
export function keyedOptions<T extends string>(
  values: readonly T[],
  keyPrefix: string,
): SelectOption<T>[] {
  return values.map((value) => ({ value, labelKey: `${keyPrefix}${value}` }));
}

/** Options dont le libellé est la valeur elle-même (tailles de page, etc.). */
export function literalOptions<T extends string | number>(values: readonly T[]): SelectOption<T>[] {
  return values.map((value) => ({ value, label: String(value) }));
}

/**
 * Langues de contenu / d'interface : nom natif balisé `lang`, filtrables par
 * nom anglais et code (un nom natif est rarement saisissable au clavier).
 */
export function languageOptions(languages: readonly LanguageDto[]): SelectOption<string>[] {
  return languages.map(({ code, nativeName, englishName }) => ({
    value: code,
    label: nativeName,
    lang: code,
    keywords: `${englishName} ${code}`,
  }));
}
