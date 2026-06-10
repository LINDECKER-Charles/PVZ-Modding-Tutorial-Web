import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { TranslationSwitcherComponent } from './translation-switcher';
import { LanguageService } from '../../../services/core/language';
import { ContentTranslation } from '../../../models/tutorial/tutorial.model';

describe('TranslationSwitcherComponent', () => {
  let fixture: ComponentFixture<TranslationSwitcherComponent>;
  let c: TranslationSwitcherComponent;
  let current: WritableSignal<string>;

  function build(opts: {
    contentLanguage: string;
    contentSlug: string;
    contentType: 'lesson' | 'topic' | 'module';
    translations?: ContentTranslation[];
  }) {
    fixture.componentRef.setInput('contentLanguage', opts.contentLanguage);
    fixture.componentRef.setInput('contentSlug', opts.contentSlug);
    fixture.componentRef.setInput('contentType', opts.contentType);
    fixture.componentRef.setInput('translations', opts.translations ?? []);
    fixture.detectChanges();
  }

  beforeEach(async () => {
    current = signal('fr');
    await TestBed.configureTestingModule({
      imports: [TranslationSwitcherComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        { provide: LanguageService, useValue: { current } as unknown as LanguageService },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(TranslationSwitcherComponent);
    c = fixture.componentInstance;
  });

  it('links inclut le contenu courant trié par libellé natif', () => {
    build({
      contentLanguage: 'fr',
      contentSlug: 'lecon-fr',
      contentType: 'lesson',
      translations: [{ language: 'en', slug: 'lesson-en', title: '' }],
    });
    const links = c['links']();
    expect(links.length).toBe(2);
    expect(links.find((l) => l.language === 'fr')!.active).toBeTrue();
    // tri : English (en) avant Français (fr)
    expect(links.map((l) => l.language)).toEqual(['en', 'fr']);
  });

  it('uiTranslation null si UI == langue du contenu', () => {
    build({ contentLanguage: 'fr', contentSlug: 's', contentType: 'topic' });
    expect(c['uiTranslation']()).toBeNull();
    expect(c['uiTranslationLink']()).toBeNull();
  });

  it('uiTranslation résolu si variante en langue d\'UI', () => {
    current.set('en');
    build({
      contentLanguage: 'fr',
      contentSlug: 's-fr',
      contentType: 'lesson',
      translations: [{ language: 'en', slug: 's-en', title: '' }],
    });
    expect(c['uiTranslation']()?.slug).toBe('s-en');
    expect(c['uiTranslationLink']()).not.toBeNull();
    expect(c['showUntranslatedBanner']()).toBeFalse();
  });

  it('bannière non traduit : UI diffère et pas de variante', () => {
    current.set('en');
    build({ contentLanguage: 'fr', contentSlug: 's', contentType: 'module' });
    expect(c['showUntranslatedBanner']()).toBeTrue();
  });

  it('hasSiblings selon les traductions fournies', () => {
    build({ contentLanguage: 'fr', contentSlug: 's', contentType: 'topic' });
    expect(c['hasSiblings']()).toBeFalse();
    build({
      contentLanguage: 'fr',
      contentSlug: 's',
      contentType: 'topic',
      translations: [{ language: 'en', slug: 'e', title: '' }],
    });
    expect(c['hasSiblings']()).toBeTrue();
  });

  it('routes par type de contenu', () => {
    build({ contentLanguage: 'fr', contentSlug: 'sl', contentType: 'lesson' });
    expect(c['links']()[0].routerLink).toContain('lecon');
    build({ contentLanguage: 'fr', contentSlug: 'st', contentType: 'topic' });
    expect(c['links']()[0].routerLink).toContain('forum');
    build({ contentLanguage: 'fr', contentSlug: 'sm', contentType: 'module' });
    expect(c['links']()[0].routerLink).toContain('module');
  });

  it('nativeName : repli sur le code inconnu', () => {
    expect(c['nativeName']('xx')).toBe('xx');
    expect(c['nativeName']('fr')).toBe('Français');
  });
});
