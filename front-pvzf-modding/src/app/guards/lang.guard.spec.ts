import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  convertToParamMap,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';

import { langChildGuard, langGuard } from './lang.guard';
import { LanguageService } from '../services/core/language';

describe('langGuard', () => {
  let language: jasmine.SpyObj<Pick<LanguageService, 'detect' | 'alignToUrl'>>;
  let router: Router;

  beforeEach(() => {
    language = jasmine.createSpyObj('LanguageService', ['detect', 'alignToUrl']);
    language.alignToUrl.and.returnValue(Promise.resolve());
    TestBed.configureTestingModule({
      providers: [{ provide: LanguageService, useValue: language }],
    });
    router = TestBed.inject(Router);
  });

  function route(lang: string | null): ActivatedRouteSnapshot {
    return { paramMap: convertToParamMap(lang === null ? {} : { lang }) } as ActivatedRouteSnapshot;
  }
  function urlState(url: string): RouterStateSnapshot {
    return { url } as RouterStateSnapshot;
  }

  function run(lang: string | null, url: string) {
    return TestBed.runInInjectionContext(() => langGuard(route(lang), urlState(url)));
  }

  it('langue valide -> alignToUrl(canonical) + true', async () => {
    const result = await run('fr', '/fr/forum');
    expect(result).toBeTrue();
    expect(language.alignToUrl).toHaveBeenCalledWith('fr');
    expect(language.detect).not.toHaveBeenCalled();
  });

  it('alias de langue canonise (zh -> zh-Hans)', () => {
    run('zh', '/zh');
    expect(language.alignToUrl).toHaveBeenCalledWith('zh-Hans');
  });

  it('langue invalide -> redirige vers langue detectee, chemin conserve', () => {
    language.detect.and.returnValue('en');
    const result = run('xx', '/xx/forum/123') as UrlTree;
    expect(result).toEqual(router.parseUrl('/en/forum/123'));
  });

  it('langue invalide a la racine -> /<detected>', () => {
    language.detect.and.returnValue('fr');
    const result = run('zz', '/zz') as UrlTree;
    expect(result).toEqual(router.parseUrl('/fr'));
  });

  it('langue invalide conserve query/fragment', () => {
    language.detect.and.returnValue('en');
    const result = run('zz', '/zz/forum?a=1#frag') as UrlTree;
    expect(result).toEqual(router.parseUrl('/en/forum?a=1#frag'));
  });

  it('langChildGuard delegue a langGuard', async () => {
    const result = await TestBed.runInInjectionContext(() =>
      langChildGuard(route('fr'), urlState('/fr')),
    );
    expect(result).toBeTrue();
    expect(language.alignToUrl).toHaveBeenCalledWith('fr');
  });
});
