import { TestBed } from '@angular/core/testing';

import { localizeCommands, localizeUrl, LocLinkPipe } from './loc-link.pipe';
import { LanguageService } from '../services/core/language';

describe('localizeUrl', () => {
  it('préfixe la langue en conservant query et fragment', () => {
    expect(localizeUrl('/forum/mon-sujet#c12', 'fr')).toBe('/fr/forum/mon-sujet#c12');
    expect(localizeUrl('messages/3?x=1', 'en')).toBe('/en/messages/3?x=1');
  });

  it('cibles externes et ancres laissées intactes', () => {
    expect(localizeUrl('https://example.com/a', 'fr')).toBe('https://example.com/a');
    expect(localizeUrl('#top', 'fr')).toBe('#top');
  });
});

describe('localizeCommands', () => {
  it('chaine interne simple -> commandes prefixees', () => {
    expect(localizeCommands('/forum', 'fr')).toEqual(['/', 'fr', 'forum']);
  });

  it('chaine racine -> [/ , lang]', () => {
    expect(localizeCommands('/', 'fr')).toEqual(['/', 'fr']);
  });

  it('chaine multi-segments', () => {
    expect(localizeCommands('/tutorial/blocks', 'en')).toEqual(['/', 'en', 'tutorial', 'blocks']);
  });

  it('cibles externes / ancres laissees intactes (string)', () => {
    expect(localizeCommands('https://x.com', 'fr')).toBe('https://x.com');
    expect(localizeCommands('mailto:a@b.c', 'fr')).toBe('mailto:a@b.c');
    expect(localizeCommands('#anchor', 'fr')).toBe('#anchor');
    expect(localizeCommands('//cdn', 'fr')).toBe('//cdn');
  });

  it('tableau vide -> [/ , lang]', () => {
    expect(localizeCommands([], 'fr')).toEqual(['/', 'fr']);
  });

  it('tableau avec tete string interne + reste', () => {
    expect(localizeCommands(['/forum', 'slug'], 'es')).toEqual(['/', 'es', 'forum', 'slug']);
  });

  it('tableau avec tete externe : renvoye tel quel (copie)', () => {
    const input = ['https://x.com', 'a'];
    expect(localizeCommands(input, 'fr')).toEqual(['https://x.com', 'a']);
  });

  it('tableau avec tete non-string : prefixe sans toucher le reste', () => {
    expect(localizeCommands([{ outlets: 'x' } as unknown], 'fr')).toEqual(['/', 'fr', { outlets: 'x' }]);
  });
});

describe('LocLinkPipe', () => {
  function setup(lang: string): LocLinkPipe {
    TestBed.configureTestingModule({
      providers: [
        LocLinkPipe,
        { provide: LanguageService, useValue: { current: () => lang } },
      ],
    });
    return TestBed.inject(LocLinkPipe);
  }

  it('transform delegue a localizeCommands avec la langue active', () => {
    const pipe = setup('fr');
    expect(pipe.transform('/forum')).toEqual(['/', 'fr', 'forum']);
  });

  it('reflete la langue courante', () => {
    const pipe = setup('ja');
    expect(pipe.transform('/')).toEqual(['/', 'ja']);
  });
});
