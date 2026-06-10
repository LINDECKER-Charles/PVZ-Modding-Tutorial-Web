import { TestBed } from '@angular/core/testing';
import { DefaultUrlSerializer, Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { of, Subject } from 'rxjs';

import { LanguageService } from './language';
import { I18nService } from '../request/i18n/i18n.service';
import { AuthService } from '../request/auth.service';
import { LanguageDto } from '../../models/i18n/i18n.model';

const serializer = new DefaultUrlSerializer();

describe('LanguageService', () => {
  let translate: {
    addLangs: jasmine.Spy;
    setFallbackLang: jasmine.Spy;
    use: jasmine.Spy;
  };
  let i18n: jasmine.SpyObj<Pick<I18nService, 'getLanguages' | 'updateUserLanguage'>>;
  let auth: jasmine.SpyObj<Pick<AuthService, 'isLogged'>>;
  let router: jasmine.SpyObj<
    Pick<Router, 'parseUrl' | 'navigate' | 'navigateByUrl'> & { url: string }
  >;
  let store: Record<string, string>;

  function setupStorage(): void {
    store = {};
    spyOn(localStorage, 'getItem').and.callFake((k) => store[k] ?? null);
    spyOn(localStorage, 'setItem').and.callFake((k, v) => (store[k] = v));
  }

  function inject(): LanguageService {
    return TestBed.inject(LanguageService);
  }

  beforeEach(() => {
    setupStorage();
    translate = {
      addLangs: jasmine.createSpy('addLangs'),
      setFallbackLang: jasmine.createSpy('setFallbackLang'),
      use: jasmine.createSpy('use').and.callFake((lang: string) => of({ lang })),
    };
    i18n = jasmine.createSpyObj('I18nService', ['getLanguages', 'updateUserLanguage']);
    i18n.getLanguages.and.returnValue(of([]));
    i18n.updateUserLanguage.and.returnValue(of({}) as never);
    auth = jasmine.createSpyObj('AuthService', ['isLogged']);
    auth.isLogged.and.returnValue(false);
    router = jasmine.createSpyObj('Router', ['parseUrl', 'navigate', 'navigateByUrl']);
    router.navigate.and.returnValue(Promise.resolve(true));
    router.navigateByUrl.and.returnValue(Promise.resolve(true));

    TestBed.configureTestingModule({
      providers: [
        { provide: TranslateService, useValue: translate },
        { provide: I18nService, useValue: i18n },
        { provide: AuthService, useValue: auth },
        { provide: Router, useValue: router },
      ],
    });
  });

  it('constructeur : addLangs + setFallbackLang (browser)', () => {
    inject();
    expect(translate.addLangs).toHaveBeenCalled();
    expect(translate.setFallbackLang).toHaveBeenCalledWith('en');
  });

  it('current part du defaut', () => {
    expect(inject().current()).toBe('en');
  });

  it('detect : repli sur navigator.languages (neutre)', () => {
    spyOnProperty(navigator, 'languages').and.returnValue(['fr-FR']);
    expect(inject().detect()).toBe('fr');
  });

  it('detect : match exact prioritaire sur le neutre', () => {
    spyOnProperty(navigator, 'languages').and.returnValue(['fr-FR', 'en']);
    // 'en' est un code supporte exact -> gagne au 1er passage avant le neutre 'fr'
    expect(inject().detect()).toBe('en');
  });

  it('detectedLang : 1re visite -> fige la langue détectée (navigateur) sous pvzf.lang.detected', () => {
    spyOnProperty(navigator, 'languages').and.returnValue(['fr-FR']);
    const service = inject();
    expect(service.detectedLang()).toBe('fr');
    expect(store['pvzf.lang.detected']).toBe('fr');
  });

  it('detectedLang : valeur figée -> indépendante du navigateur courant', () => {
    store['pvzf.lang.detected'] = 'es';
    spyOnProperty(navigator, 'languages').and.returnValue(['fr-FR']);
    expect(inject().detectedLang()).toBe('es'); // figée, pas recalculée
  });

  it('init : choix explicite persistant -> applique sans renavigation', async () => {
    store['lang'] = 'fr';
    store['lang-explicit'] = '1';
    const service = inject();
    await service.init();

    expect(service.current()).toBe('fr');
    expect(translate.use).toHaveBeenCalledWith('fr');
    expect(store['lang']).toBe('fr');
  });

  it('init : sans choix explicite -> langue navigateur', async () => {
    spyOnProperty(navigator, 'languages').and.returnValue(['es-ES']);
    const service = inject();
    await service.init();
    expect(service.current()).toBe('es');
  });

  it('init : hydrate languagesState depuis i18n.getLanguages', async () => {
    const langs: LanguageDto[] = [{ code: 'fr', nativeName: 'Francais', englishName: 'French' }];
    i18n.getLanguages.and.returnValue(of(langs));
    spyOnProperty(navigator, 'languages').and.returnValue(['en']);
    const service = inject();
    await service.init();
    expect(service.languages()).toEqual(langs);
  });

  it('init : erreur getLanguages neutralisee', async () => {
    i18n.getLanguages.and.returnValue(new Subject<LanguageDto[]>().asObservable());
    spyOnProperty(navigator, 'languages').and.returnValue(['en']);
    const service = inject();
    await service.init();
    expect(service.languages()).toEqual([]);
  });

  it('alignToUrl : met <html lang> et applique si differente', () => {
    const service = inject();
    service.alignToUrl('fr');
    expect(document.documentElement.getAttribute('lang')).toBe('fr');
    expect(service.current()).toBe('fr');
  });

  it('alignToUrl : code invalide -> no-op', () => {
    const service = inject();
    service.alignToUrl('zz');
    expect(service.current()).toBe('en');
  });

  it('alignToUrl : logge -> synchronise le compte', async () => {
    auth.isLogged.and.returnValue(true);
    await inject().alignToUrl('fr');
    expect(i18n.updateUserLanguage).toHaveBeenCalledWith('fr');
  });

  it('setLanguage : commute, persiste explicit, renavigue', () => {
    router.url = '/en/forum';
    router.parseUrl.and.callFake((u: string) => serializer.parse(u));
    const service = inject();
    service.setLanguage('fr');

    expect(service.current()).toBe('fr');
    expect(store['lang']).toBe('fr');
    expect(store['lang-explicit']).toBe('1');
    expect(router.navigateByUrl).toHaveBeenCalled();
  });

  it('setLanguage : meme langue -> no-op', () => {
    const service = inject();
    service.setLanguage('en');
    expect(router.navigateByUrl).not.toHaveBeenCalled();
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('setLanguage : code invalide -> no-op', () => {
    const service = inject();
    service.setLanguage('zz');
    expect(service.current()).toBe('en');
  });

  it('setLanguage : URL racine -> renavigue (navigate ou navigateByUrl)', () => {
    router.url = '/';
    router.parseUrl.and.callFake((u: string) => serializer.parse(u));
    inject().setLanguage('fr');
    expect(router.navigate.calls.any() || router.navigateByUrl.calls.any()).toBeTrue();
  });

  it('setLanguage : logge -> synchronise le compte', () => {
    auth.isLogged.and.returnValue(true);
    router.url = '/en';
    router.parseUrl.and.callFake((u: string) => serializer.parse(u));
    inject().setLanguage('fr');
    expect(i18n.updateUserLanguage).toHaveBeenCalledWith('fr');
  });
});
