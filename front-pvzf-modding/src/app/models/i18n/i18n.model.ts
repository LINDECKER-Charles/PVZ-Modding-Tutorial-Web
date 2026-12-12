/**
 * Modèle i18n front, aligné sur le backend (SupportedLanguages / LanguageResolver).
 * Toute évolution de la liste des langues doit rester synchronisée des deux côtés.
 */

export interface LanguageDto {
  code: string;
  nativeName: string;
  englishName: string;
}

/** Langues supportées (ordre d'affichage), identique au registre backend. */
export const SUPPORTED_LANGUAGES: readonly string[] = [
  'zh-Hans', 'en', 'es', 'fr', 'vi', 'ja', 'ko', 'uk',
] as const;

/** Repli ultime, identique à SupportedLanguages.Default. */
export const DEFAULT_LANGUAGE = 'en';

/** Noms natifs (repli si l'appel GET /api/i18n/languages échoue). */
export const NATIVE_NAMES: Readonly<Record<string, string>> = {
  'zh-Hans': '简体中文',
  en: 'English',
  es: 'Español',
  fr: 'Français',
  vi: 'Tiếng Việt',
  ja: '日本語',
  ko: '한국어',
  uk: 'Українська',
};

/**
 * Sens d'écriture (`<html dir>`). Toutes les langues supportées s'écrivent de gauche à
 * droite ; une langue RTL (ar, he, fa...) ajoutée au registre doit figurer ici.
 */
const RTL_LANGUAGES: ReadonlySet<string> = new Set<string>();

export function textDirection(code: string): 'ltr' | 'rtl' {
  return RTL_LANGUAGES.has(code) ? 'rtl' : 'ltr';
}

/** Alias région/script -> code supporté (mêmes pièges navigateurs que le backend). */
const ALIASES: Readonly<Record<string, string>> = {
  zh: 'zh-Hans',
  'zh-cn': 'zh-Hans',
  'zh-sg': 'zh-Hans',
  'zh-hans': 'zh-Hans',
  'zh-tw': 'zh-Hans',
  'zh-hk': 'zh-Hans',
  'zh-hant': 'zh-Hans',
};

/** Retourne le code supporté canonique, ou null si non supporté (casse-insensible). */
export function canonicalLanguage(code: string | null | undefined): string | null {
  if (!code) return null;
  const lower = code.trim().toLowerCase();
  if (lower in ALIASES) return ALIASES[lower];
  return SUPPORTED_LANGUAGES.find((c) => c.toLowerCase() === lower) ?? null;
}

/**
 * Équivalent navigateur de l'algorithme Accept-Language du backend :
 * deux passes (exact/alias, puis neutre) sur navigator.languages ordonné.
 */
export function matchNavigatorLanguage(languages: readonly string[]): string {
  for (const c of languages) {
    const exact = canonicalLanguage(c);
    if (exact) return exact;
  }
  for (const c of languages) {
    const neutral = canonicalLanguage(c.split('-')[0]);
    if (neutral) return neutral;
  }
  return DEFAULT_LANGUAGE;
}
