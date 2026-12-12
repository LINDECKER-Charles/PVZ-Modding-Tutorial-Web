import {
  SelectItem,
  buildSelectModel,
  filterSections,
  firstEnabled,
  lastEnabled,
  moveActive,
  normalizeSearch,
  typeaheadMatch,
} from './select.model';
import { keyedOptions, languageOptions, literalOptions } from './select-options';

describe('select.model', () => {
  const items: SelectItem<string>[] = [
    { value: 'a', label: 'Apple' },
    { value: 'b', label: 'Banana' },
    { label: 'Berries', options: [{ value: 'c', label: 'Cherry' }, { value: 'd', label: 'Blueberry' }] },
    { value: 'e', label: 'Éclair', keywords: 'pastry' },
  ];

  describe('buildSelectModel', () => {
    it('aplatit en index stables et regroupe les options libres consécutives', () => {
      const model = buildSelectModel(items);
      expect(model.flat.map((f) => f.index)).toEqual([0, 1, 2, 3, 4]);
      expect(model.flat.map((f) => f.option.value)).toEqual(['a', 'b', 'c', 'd', 'e']);
      expect(model.sections.length).toBe(3);
      expect(model.sections[0].group).toBeNull();
      expect(model.sections[0].options.length).toBe(2);
      expect(model.sections[1].group?.label).toBe('Berries');
      expect(model.sections[2].options[0].index).toBe(4);
    });

    it('liste vide : aucune section', () => {
      expect(buildSelectModel([])).toEqual({ sections: [], flat: [] });
    });
  });

  describe('filterSections', () => {
    const sections = buildSelectModel(items).sections;
    const labelOf = (o: { label?: string }) => o.label ?? '';

    it('requête vide : sections inchangées', () => {
      expect(filterSections(sections, '  ', labelOf)).toBe(sections);
    });

    it('filtre par sous-chaîne, sans casse ni diacritiques, et retire les sections vides', () => {
      const result = filterSections(sections, 'ECLA', labelOf);
      expect(result.length).toBe(1);
      expect(result[0].options.map((f) => f.option.value)).toEqual(['e']);
    });

    it('prend en compte les mots-clés', () => {
      const result = filterSections(sections, 'pastry', labelOf);
      expect(result.flatMap((s) => s.options).map((f) => f.option.value)).toEqual(['e']);
    });

    it('conserve le groupe des options retenues', () => {
      const result = filterSections(sections, 'berry', labelOf);
      expect(result.length).toBe(1);
      expect(result[0].group?.label).toBe('Berries');
      expect(result[0].options.map((f) => f.index)).toEqual([3]);
    });
  });

  describe('navigation', () => {
    const disabled = [true, false, true, false, false, true];

    it('firstEnabled / lastEnabled', () => {
      expect(firstEnabled(disabled)).toBe(1);
      expect(lastEnabled(disabled)).toBe(4);
      expect(firstEnabled([true])).toBe(-1);
      expect(lastEnabled([true])).toBe(-1);
    });

    it('moveActive saute les désactivées sans boucler', () => {
      expect(moveActive(disabled, 1, 1)).toBe(3);
      expect(moveActive(disabled, 3, -1)).toBe(1);
      expect(moveActive(disabled, 4, 1)).toBe(4);
      expect(moveActive(disabled, 1, -1)).toBe(1);
    });

    it('moveActive sans position : première ou dernière active', () => {
      expect(moveActive(disabled, -1, 1)).toBe(1);
      expect(moveActive(disabled, -1, -1)).toBe(4);
      expect(moveActive([], -1, 1)).toBe(-1);
    });

    it('moveActive par page : borne puis recule vers une option active', () => {
      expect(moveActive(disabled, 1, 10)).toBe(4);
      expect(moveActive(disabled, 4, -10)).toBe(1);
    });
  });

  describe('typeaheadMatch', () => {
    const labels = ['Apple', 'Banana', 'Blueberry', 'Cherry', 'Bacon'];
    const none = labels.map(() => false);

    it('une lettre : option suivante commençant par elle, en boucle', () => {
      expect(typeaheadMatch(labels, none, 'b', -1)).toBe(1);
      expect(typeaheadMatch(labels, none, 'b', 1)).toBe(2);
      expect(typeaheadMatch(labels, none, 'b', 4)).toBe(1);
    });

    it('lettre répétée : fait défiler les options de cette lettre', () => {
      expect(typeaheadMatch(labels, none, 'bb', 1)).toBe(2);
    });

    it('chaîne : correspondance depuis la position courante incluse', () => {
      expect(typeaheadMatch(labels, none, 'bl', 2)).toBe(2);
      expect(typeaheadMatch(labels, none, 'bac', 0)).toBe(4);
    });

    it('ignore les désactivées, la casse et les accents ; -1 sans correspondance', () => {
      expect(typeaheadMatch(labels, [false, true, false, false, false], 'b', -1)).toBe(2);
      expect(typeaheadMatch(['Éclair'], [false], 'e', -1)).toBe(0);
      expect(typeaheadMatch(labels, none, 'z', 0)).toBe(-1);
      expect(typeaheadMatch(labels, none, '', 0)).toBe(-1);
    });
  });

  it('normalizeSearch retire casse, accents et espaces de bord', () => {
    expect(normalizeSearch('  Tiếng Việt ')).toBe('tieng viet');
  });

  describe('fabriques d\'options', () => {
    it('keyedOptions préfixe la clé i18n', () => {
      expect(keyedOptions(['all', 'open'], 'admin.status.')).toEqual([
        { value: 'all', labelKey: 'admin.status.all' },
        { value: 'open', labelKey: 'admin.status.open' },
      ]);
    });

    it('literalOptions affiche la valeur', () => {
      expect(literalOptions([20, 50])).toEqual([
        { value: 20, label: '20' },
        { value: 50, label: '50' },
      ]);
    });

    it('languageOptions : nom natif, lang et mots-clés', () => {
      expect(languageOptions([{ code: 'ja', nativeName: '日本語', englishName: 'Japanese' }])).toEqual([
        { value: 'ja', label: '日本語', lang: 'ja', keywords: 'Japanese ja' },
      ]);
    });
  });
});
