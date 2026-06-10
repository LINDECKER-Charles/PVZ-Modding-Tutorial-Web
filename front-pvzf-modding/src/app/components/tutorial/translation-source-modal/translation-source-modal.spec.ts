import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { TranslationSourceModalComponent } from './translation-source-modal';
import { ModuleService } from '../../../services/request/tutorial/module.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { ModuleTranslationCandidate } from '../../../models/tutorial/tutorial.model';

function ev(value: string): Event {
  return { target: { value } } as unknown as Event;
}

describe('TranslationSourceModalComponent', () => {
  let moduleService: jasmine.SpyObj<ModuleService>;

  const m = (c: TranslationSourceModalComponent) => c as any;

  function build(): TranslationSourceModalComponent {
    moduleService = jasmine.createSpyObj<ModuleService>('ModuleService', ['searchModulesForTranslation']);
    moduleService.searchModulesForTranslation.and.returnValue(
      of([{ id: 1, slug: 's', title: 'Source', language: 'fr' }] as ModuleTranslationCandidate[]),
    );

    TestBed.configureTestingModule({
      imports: [TranslationSourceModalComponent],
      providers: [
        ...commonTestProviders(),
        { provide: ModuleService, useValue: moduleService },
      ],
    });

    const fixture = TestBed.createComponent(TranslationSourceModalComponent);
    const c = fixture.componentInstance;
    c.targetLanguage = 'fr';
    return c;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('open=true réinitialise l état de recherche', () => {
    const c = build();
    m(c).term.set('x');
    m(c).results.set([{ id: 1 } as any]);
    c.open = true;
    expect(m(c).isOpen()).toBeTrue();
    expect(m(c).term()).toBe('');
    expect(m(c).results()).toEqual([]);
  });

  it('ignore les termes < 2 caractères', () => {
    const c = build();
    m(c).onTermInput(ev('a'));
    expect(m(c).results()).toEqual([]);
    expect(m(c).searched()).toBeFalse();
    expect(moduleService.searchModulesForTranslation).not.toHaveBeenCalled();
  });

  it('recherche (debounce) appelle le service et publie les résultats', fakeAsync(() => {
    const c = build();
    c.targetLanguage = 'fr';
    m(c).onTermInput(ev('fus'));
    expect(m(c).loading()).toBeTrue();
    tick(300);
    expect(moduleService.searchModulesForTranslation).toHaveBeenCalledWith(0, 'fr', 'fus');
    expect(m(c).results().length).toBe(1);
    expect(m(c).loading()).toBeFalse();
    expect(m(c).searched()).toBeTrue();
  }));

  it('erreur de recherche bascule errored', fakeAsync(() => {
    const c = build();
    moduleService.searchModulesForTranslation.and.returnValue(throwError(() => new Error('boom')));
    m(c).onTermInput(ev('fus'));
    tick(300);
    expect(m(c).errored()).toBeTrue();
    expect(m(c).results()).toEqual([]);
  }));

  it('showEmpty true seulement après une recherche valide sans résultat', fakeAsync(() => {
    const c = build();
    moduleService.searchModulesForTranslation.and.returnValue(of([]));
    m(c).onTermInput(ev('zzz'));
    tick(300);
    expect(m(c).showEmpty()).toBeTrue();
  }));

  it('onSelect émet le candidat', () => {
    const c = build();
    const spy = jasmine.createSpy('selected');
    c.selected.subscribe(spy);
    const cand: ModuleTranslationCandidate = { id: 1, slug: 's', title: 'S', language: 'fr' };
    m(c).onSelect(cand);
    expect(spy).toHaveBeenCalledWith(cand);
  });

  it('Échap émet cancel', () => {
    const c = build();
    const spy = jasmine.createSpy('cancel');
    c.cancel.subscribe(spy);
    m(c).onKeydown({ key: 'Escape', stopPropagation: () => {} } as KeyboardEvent);
    expect(spy).toHaveBeenCalled();
  });

  it('targetLanguageName retombe sur le code natif', () => {
    const c = build();
    c.targetLanguage = 'fr';
    expect(m(c).targetLanguageName()).toBe('Français');
  });
});
