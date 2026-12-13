import type { IconName } from '../icon/icon.component';
import type { PvzfSpriteName } from '../pvzf-sprite/pvzf-sprites';

/**
 * Option d'une liste déroulante `app-select`.
 *
 * Le libellé est soit littéral (`label` : nom propre, nom natif, nombre), soit une
 * clé i18n (`labelKey`, prioritaire) traduite par le composant. Fournis ensemble,
 * `label` sert de repli quand la clé manque au catalogue (contenu créé en base).
 */
export interface SelectOption<T> {
  readonly value: T;
  readonly label?: string;
  readonly labelKey?: string;
  readonly disabled?: boolean;
  /** Icône SVG partagée affichée avant le libellé. */
  readonly icon?: IconName;
  /** Sprite PvZ affiché avant le libellé (prioritaire sur `icon`). */
  readonly sprite?: PvzfSpriteName;
  /** Langue du libellé (BCP 47), ex. noms natifs des langues. */
  readonly lang?: string;
  /** Termes additionnels pris en compte par le filtre (ex. nom anglais, code). */
  readonly keywords?: string;
}

/** Groupe d'options avec un intitulé (rendu `role="group"`). */
export interface SelectGroup<T> {
  readonly label?: string;
  readonly labelKey?: string;
  readonly options: readonly SelectOption<T>[];
}

export type SelectItem<T> = SelectOption<T> | SelectGroup<T>;

/** Habillage du déclencheur, aligné sur les champs voisins de chaque contexte. */
export type SelectAppearance = 'field' | 'wood' | 'pill' | 'compact' | 'nav';

/** Option aplatie : `index` est stable (position dans la liste complète). */
export interface FlatOption<T> {
  readonly option: SelectOption<T>;
  readonly index: number;
}

/** Suite d'options consécutives, groupée (`group`) ou non. */
export interface SelectSection<T> {
  readonly key: number;
  readonly group: SelectGroup<T> | null;
  readonly options: readonly FlatOption<T>[];
}

export interface SelectModel<T> {
  readonly sections: readonly SelectSection<T>[];
  readonly flat: readonly FlatOption<T>[];
}

export function isSelectGroup<T>(item: SelectItem<T>): item is SelectGroup<T> {
  return Array.isArray((item as SelectGroup<T>).options);
}

/** Aplatis les items en sections ordonnées ; les options libres consécutives partagent une section. */
export function buildSelectModel<T>(items: readonly SelectItem<T>[]): SelectModel<T> {
  const sections: { key: number; group: SelectGroup<T> | null; options: FlatOption<T>[] }[] = [];
  const flat: FlatOption<T>[] = [];

  const push = (option: SelectOption<T>, target: FlatOption<T>[]): void => {
    const entry = { option, index: flat.length };
    flat.push(entry);
    target.push(entry);
  };

  for (const item of items) {
    if (isSelectGroup(item)) {
      const section = { key: sections.length, group: item, options: [] as FlatOption<T>[] };
      sections.push(section);
      item.options.forEach((option) => push(option, section.options));
      continue;
    }
    let current = sections.at(-1);
    if (!current || current.group !== null) {
      current = { key: sections.length, group: null, options: [] };
      sections.push(current);
    }
    push(item, current.options);
  }

  return { sections, flat };
}

/** Normalisation de recherche : casse et diacritiques ignorés. */
export function normalizeSearch(text: string): string {
  return text.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase().trim();
}

/** Sections dont les options contiennent `query` (libellé ou mots-clés) ; sections vides retirées. */
export function filterSections<T>(
  sections: readonly SelectSection<T>[],
  query: string,
  labelOf: (option: SelectOption<T>) => string,
): readonly SelectSection<T>[] {
  const needle = normalizeSearch(query);
  if (!needle) return sections;

  return sections
    .map((section) => ({
      ...section,
      options: section.options.filter(({ option }) =>
        normalizeSearch(`${labelOf(option)} ${option.keywords ?? ''}`).includes(needle),
      ),
    }))
    .filter((section) => section.options.length > 0);
}

export function firstEnabled(disabled: readonly boolean[]): number {
  return disabled.findIndex((d) => !d);
}

export function lastEnabled(disabled: readonly boolean[]): number {
  for (let i = disabled.length - 1; i >= 0; i--) {
    if (!disabled[i]) return i;
  }
  return -1;
}

/**
 * Déplace la position active de `delta` (±1 flèches, ±10 pages) en sautant les
 * options désactivées, sans boucler. Sans position courante : première (delta > 0)
 * ou dernière option active. Reste sur place si rien d'activable dans la direction.
 */
export function moveActive(disabled: readonly boolean[], from: number, delta: number): number {
  const count = disabled.length;
  if (count === 0) return -1;
  const dir = delta >= 0 ? 1 : -1;
  if (from < 0) return dir > 0 ? firstEnabled(disabled) : lastEnabled(disabled);

  const target = Math.min(count - 1, Math.max(0, from + delta));
  for (let i = target; i >= 0 && i < count; i += dir) {
    if (!disabled[i]) return i;
  }
  for (let i = target - dir; dir > 0 ? i > from : i < from; i -= dir) {
    if (!disabled[i]) return i;
  }
  return from;
}

/**
 * Saisie rapide (APG) : une même lettre répétée fait défiler les options qui
 * commencent par elle, à partir de la suivante ; une chaîne plus longue cherche
 * dès la position courante. Retourne -1 sans correspondance.
 */
export function typeaheadMatch(
  labels: readonly string[],
  disabled: readonly boolean[],
  buffer: string,
  from: number,
): number {
  const query = normalizeSearch(buffer);
  const count = labels.length;
  if (!query || count === 0) return -1;

  const repeated = [...query].every((char) => char === query[0]);
  const needle = repeated ? query[0] : query;
  const start = from + (repeated ? 1 : 0);

  for (let i = 0; i < count; i++) {
    const pos = (((start + i) % count) + count) % count;
    if (!disabled[pos] && normalizeSearch(labels[pos]).startsWith(needle)) return pos;
  }
  return -1;
}
