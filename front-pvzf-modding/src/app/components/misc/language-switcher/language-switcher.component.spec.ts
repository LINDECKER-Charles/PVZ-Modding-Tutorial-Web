import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { LanguageSwitcherComponent } from './language-switcher.component';
import { LanguageService } from '../../../services/core/language';
import { LanguageDto, SUPPORTED_LANGUAGES } from '../../../models/i18n/i18n.model';

describe('LanguageSwitcherComponent', () => {
  let fixture: ComponentFixture<LanguageSwitcherComponent>;
  let component: LanguageSwitcherComponent;
  let current: WritableSignal<string>;
  let languages: WritableSignal<LanguageDto[]>;
  let setLanguage: jasmine.Spy;

  beforeEach(async () => {
    current = signal('fr');
    languages = signal<LanguageDto[]>([]);
    setLanguage = jasmine.createSpy('setLanguage');

    const langService = {
      current,
      languages,
      setLanguage,
    } as unknown as LanguageService;

    await TestBed.configureTestingModule({
      imports: [LanguageSwitcherComponent, TranslateModule.forRoot()],
      providers: [{ provide: LanguageService, useValue: langService }],
    }).compileComponents();

    fixture = TestBed.createComponent(LanguageSwitcherComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('repli statique sur SUPPORTED_LANGUAGES si l\'API ne fournit rien', () => {
    expect(component.options().length).toBe(SUPPORTED_LANGUAGES.length);
    expect(component.options().map((o) => o.code)).toEqual([...SUPPORTED_LANGUAGES]);
  });

  it('utilise les langues backend quand disponibles', () => {
    languages.set([{ code: 'en', nativeName: 'English', englishName: 'English' }]);
    expect(component.options()).toEqual([
      { code: 'en', nativeName: 'English', englishName: 'English' },
    ]);
  });

  it('onChange délègue à setLanguage', () => {
    component.onChange({ target: { value: 'ko' } } as unknown as Event);
    expect(setLanguage).toHaveBeenCalledWith('ko');
  });

  it('expose la langue courante', () => {
    expect(component.current()).toBe('fr');
  });
});
