import { EnvironmentProviders, Provider } from '@angular/core';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideTranslateService, TranslateLoader } from '@ngx-translate/core';
import { Observable, of } from 'rxjs';

const emptyParamMap = convertToParamMap({});

/**
 * Loader de traduction no-op pour les tests : renvoie un dictionnaire vide (les
 * clés i18n sont rendues telles quelles par `TranslateService.instant`). Évite
 * toute requête HTTP vers `/assets/i18n/*.json` pendant les specs.
 */
class FakeTranslateLoader implements TranslateLoader {
  getTranslation(): Observable<Record<string, string>> {
    return of({});
  }
}

/**
 * Stub minimal d'`ActivatedRoute` couvrant les usages courants des composants
 * (snapshot + observables de paramètres vides). Suffisant pour les tests de
 * création qui ne rendent pas le composant via un `router-outlet`.
 */
export const activatedRouteStub = {
  snapshot: {
    paramMap: emptyParamMap,
    queryParamMap: emptyParamMap,
    params: {},
    queryParams: {},
    data: {},
  },
  paramMap: of(emptyParamMap),
  queryParamMap: of(emptyParamMap),
  params: of({}),
  queryParams: of({}),
  data: of({}),
};

/**
 * Providers communs aux specs : HttpClient (+ backend de test), routeur et
 * `ActivatedRoute`. À étaler dans le tableau `providers` d'un `TestBed`.
 *
 *   TestBed.configureTestingModule({ imports: [Cmp], providers: [...commonTestProviders()] })
 */
export function commonTestProviders(): (Provider | EnvironmentProviders)[] {
  return [
    provideHttpClient(withXhr()),
    provideHttpClientTesting(),
    provideRouter([]),
    { provide: ActivatedRoute, useValue: activatedRouteStub },
    provideTranslateService({
      fallbackLang: 'en',
      loader: { provide: TranslateLoader, useClass: FakeTranslateLoader },
    }),
  ];
}
