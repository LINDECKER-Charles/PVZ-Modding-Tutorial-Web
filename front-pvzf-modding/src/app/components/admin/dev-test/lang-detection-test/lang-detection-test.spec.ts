import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { LangDetectionTest } from './lang-detection-test';
import { LanguageService } from '../../../../services/core/language';
import { I18nService } from '../../../../services/request/i18n/i18n.service';
import { DEFAULT_LANGUAGE } from '../../../../models/i18n/i18n.model';

describe('LangDetectionTest', () => {
  let fixture: ComponentFixture<LangDetectionTest>;
  let component: LangDetectionTest;
  let i18n: jasmine.SpyObj<I18nService>;
  let setLanguage: jasmine.Spy;

  async function create() {
    fixture = TestBed.createComponent(LangDetectionTest);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
  }

  beforeEach(async () => {
    i18n = jasmine.createSpyObj<I18nService>('I18nService', ['detect', 'getLanguages']);
    i18n.detect.and.returnValue(of({ language: 'fr' }));
    i18n.getLanguages.and.returnValue(of([{ code: 'fr', nativeName: 'Français', englishName: 'French' }]));
    setLanguage = jasmine.createSpy('setLanguage');

    await TestBed.configureTestingModule({
      imports: [LangDetectionTest, TranslateModule.forRoot()],
      providers: [
        { provide: LanguageService, useValue: { current: signal('fr'), setLanguage } as unknown as LanguageService },
        { provide: I18nService, useValue: i18n },
      ],
    }).compileComponents();
  });

  it('ngOnInit : renseigne navigator + serveur + langues API', async () => {
    await create();
    expect(component.navigatorLanguages().length).toBeGreaterThan(0);
    expect(component.serverDetected()).toBe('fr');
    expect(component.serverLoading()).toBeFalse();
    expect(component.apiLanguages().length).toBe(1);
  });

  it('refreshServer : erreur -> serverError', async () => {
    i18n.detect.and.returnValue(throwError(() => new Error('boom')));
    await create();
    expect(component.serverError()).toBeTrue();
    expect(component.serverLoading()).toBeFalse();
  });

  it('customResult : parse une liste façon navigator (q ignoré)', async () => {
    await create();
    component.customInput.set('fr-CA,fr;q=0.9,en-US;q=0.8');
    expect(component.customResult()).toBe('fr');
  });

  it('customResult : entrée vide -> langue par défaut', async () => {
    await create();
    component.customInput.set('   ');
    expect(component.customResult()).toBe(DEFAULT_LANGUAGE);
  });

  it('onCustomInput met à jour le signal', async () => {
    await create();
    component.onCustomInput({ target: { value: 'ja' } } as unknown as Event);
    expect(component.customInput()).toBe('ja');
  });

  it('switchTo délègue à LanguageService', async () => {
    await create();
    component.switchTo('ko');
    expect(setLanguage).toHaveBeenCalledWith('ko');
  });

  it('nativeName : repli sur le code inconnu', async () => {
    await create();
    expect(component.nativeName('fr')).toBe('Français');
    expect(component.nativeName('zz')).toBe('zz');
  });
});
