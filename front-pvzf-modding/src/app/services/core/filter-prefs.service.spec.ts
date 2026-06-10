import { TestBed } from '@angular/core/testing';

import { FilterPrefsService } from './filter-prefs.service';

interface DemoPrefs {
  lang: string;
  sort: string;
  perPage: number;
}

describe('FilterPrefsService', () => {
  let service: FilterPrefsService;
  let store: Record<string, string>;

  const DEFAULTS: DemoPrefs = { lang: 'en', sort: 'recent', perPage: 20 };

  beforeEach(() => {
    store = {};
    spyOn(localStorage, 'getItem').and.callFake((k) => store[k] ?? null);
    spyOn(localStorage, 'setItem').and.callFake((k, v) => (store[k] = v));
    TestBed.configureTestingModule({});
    service = TestBed.inject(FilterPrefsService);
  });

  it('get : clé absente -> defaults (copie)', () => {
    const result = service.get<DemoPrefs>('demo', DEFAULTS);
    expect(result).toEqual(DEFAULTS);
    expect(result).not.toBe(DEFAULTS);
  });

  it('get : fusionne le stocké sur les defaults', () => {
    store['pvzf.filters.demo'] = JSON.stringify({ lang: 'fr' });
    const result = service.get<DemoPrefs>('demo', DEFAULTS);
    expect(result).toEqual({ lang: 'fr', sort: 'recent', perPage: 20 });
  });

  it('get : JSON invalide -> defaults (pas de crash)', () => {
    store['pvzf.filters.demo'] = '{not json';
    expect(service.get<DemoPrefs>('demo', DEFAULTS)).toEqual(DEFAULTS);
  });

  it('get : type incompatible ignoré (migration douce)', () => {
    store['pvzf.filters.demo'] = JSON.stringify({ perPage: 'oops', lang: 'fr' });
    const result = service.get<DemoPrefs>('demo', DEFAULTS);
    expect(result.perPage).toBe(20); // type mismatch -> défaut
    expect(result.lang).toBe('fr');
  });

  it('get : champ hors schéma ignoré', () => {
    store['pvzf.filters.demo'] = JSON.stringify({ lang: 'fr', legacy: 'x' });
    const result = service.get<DemoPrefs>('demo', DEFAULTS) as unknown as Record<string, unknown>;
    expect(result['legacy']).toBeUndefined();
  });

  it('patch : écrit un delta sans écraser les autres champs', () => {
    service.patch<DemoPrefs>('demo', { lang: 'fr' });
    service.patch<DemoPrefs>('demo', { sort: 'top' });
    const persisted = JSON.parse(store['pvzf.filters.demo']);
    expect(persisted).toEqual({ lang: 'fr', sort: 'top' });
  });

  it('patch : préserve les champs persistés hors du delta (forward-compat)', () => {
    store['pvzf.filters.demo'] = JSON.stringify({ lang: 'fr', status: 'drafts' });
    service.patch<DemoPrefs>('demo', { sort: 'top' });
    const persisted = JSON.parse(store['pvzf.filters.demo']);
    expect(persisted.status).toBe('drafts'); // champ futur (PP-F1) conservé
    expect(persisted.sort).toBe('top');
  });
});
