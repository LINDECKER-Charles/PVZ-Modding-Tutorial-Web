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
    c['term'].set('x');
    c['results'].set([{ id: 1 } as unknown as ModuleTranslationCandidate]);
    c.open = true;
    expect(c['isOpen']()).toBeTrue();
    expect(c['term']()).toBe('');
    expect(c['results']()).toEqual([]);
  });

  it('ignore les termes < 2 caractères', () => {
    const c = build();
    c['onTermInput'](ev('a'));
    expect(c['results']()).toEqual([]);
    expect(c['searched']()).toBeFalse();
    expect(moduleService.searchModulesForTranslation).not.toHaveBeenCalled();
  });

  it('recherche (debounce) appelle le service et publie les résultats', fakeAsync(() => {
    const c = build();
    c.targetLanguage = 'fr';
    c['onTermInput'](ev('fus'));
    expect(c['loading']()).toBeTrue();
    tick(300);
    expect(moduleService.searchModulesForTranslation).toHaveBeenCalledWith(0, 'fr', 'fus');
    expect(c['results']().length).toBe(1);
    expect(c['loading']()).toBeFalse();
    expect(c['searched']()).toBeTrue();
  }));

  it('erreur de recherche bascule errored', fakeAsync(() => {
    const c = build();
    moduleService.searchModulesForTranslation.and.returnValue(throwError(() => new Error('boom')));
    c['onTermInput'](ev('fus'));
    tick(300);
    expect(c['errored']()).toBeTrue();
    expect(c['results']()).toEqual([]);
  }));

  it('showEmpty true seulement après une recherche valide sans résultat', fakeAsync(() => {
    const c = build();
    moduleService.searchModulesForTranslation.and.returnValue(of([]));
    c['onTermInput'](ev('zzz'));
    tick(300);
    expect(c['showEmpty']()).toBeTrue();
  }));

  it('onSelect émet le candidat', () => {
    const c = build();
    const spy = jasmine.createSpy('selected');
    c.selected.subscribe(spy);
    const cand: ModuleTranslationCandidate = { id: 1, slug: 's', title: 'S', language: 'fr' };
    c['onSelect'](cand);
    expect(spy).toHaveBeenCalledWith(cand);
  });

  it('Échap émet cancel', () => {
    const c = build();
    const spy = jasmine.createSpy('cancel');
    c.dismissed.subscribe(spy);
    c['onKeydown']({ key: 'Escape', stopPropagation: () => {} } as KeyboardEvent);
    expect(spy).toHaveBeenCalled();
  });

  it('targetLanguageName retombe sur le code natif', () => {
    const c = build();
    c.targetLanguage = 'fr';
    expect(c['targetLanguageName']()).toBe('Français');
  });
});
