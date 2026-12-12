import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ActivatedRoute, NavigationEnd, Router } from '@angular/router';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { of, Subject, throwError } from 'rxjs';

import { App } from './app';
import { siteConfig } from './site.config';
import { MetaService } from './services/meta/meta.service';
import { AuthService } from './services/request/auth.service';
import { Theme } from './services/core/theme';

describe('App', () => {
  let events$: Subject<unknown>;
  let routeData: Record<string, unknown>;
  let meta: jasmine.SpyObj<MetaService>;
  let auth: { ensureSession: jasmine.Spy };

  function leafRoute() {
    return { outlet: 'primary', firstChild: null, get data() { return of(routeData); } };
  }

  function configure(url = '/en/tutorial'): void {
    events$ = new Subject();
    routeData = {};
    meta = jasmine.createSpyObj<MetaService>('MetaService', [
      'updateTitle', 'updateDescription', 'updateCanonical', 'removeCanonical', 'updateRobots',
      'updateOgTitle', 'updateOgDescription', 'updateShareImage', 'updateOgUrl',
      'updateOgType', 'updateOgLocale', 'updateOgLocaleAlternates', 'updateAlternates',
      'updateTwitterTitle', 'updateTwitterDescription', 'setJsonLd', 'clearJsonLd',
    ]);
    auth = { ensureSession: jasmine.createSpy('ensureSession').and.returnValue(of(false)) };

    const router = { events: events$.asObservable(), url };
    const activatedRoute = { outlet: 'primary', firstChild: leafRoute() };

    TestBed.configureTestingModule({
      imports: [App, TranslateModule.forRoot()],
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(withXhr()),
        provideHttpClientTesting(),
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: activatedRoute },
        { provide: MetaService, useValue: meta },
        { provide: AuthService, useValue: auth },
        { provide: Theme, useValue: { current: () => 'light' } },
      ],
    });

    // Catalogue minimal pour les clés SEO consommées par App (titres/descriptions).
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      seo: {
        tutorial: { title: 'Tuto', description: 'desc' },
        default: { description: 'default-desc' },
      },
    });
    translate.use('en');
  }

  it('crée le composant et expose le titre configuré', () => {
    configure();
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
    expect(fixture.componentInstance['title']()).toBe(siteConfig.name);
  });

  it('ngOnInit amorce la session', async () => {
    configure();
    const fixture = TestBed.createComponent(App);
    await fixture.componentInstance.ngOnInit();
    expect(auth.ensureSession).toHaveBeenCalled();
  });

  it('échec de session : log mais pas de crash', async () => {
    configure();
    auth.ensureSession.and.returnValue(throwError(() => new Error('init-fail')));
    const errSpy = spyOn(console, 'error');
    const fixture = TestBed.createComponent(App);
    await fixture.componentInstance.ngOnInit();
    expect(errSpy).toHaveBeenCalled();
  });

  it('NavigationEnd page indexable : met à jour meta + alternates', async () => {
    configure('/en/tutorial');
    routeData = {
      titleKey: 'seo.tutorial.title',
      descriptionKey: 'seo.tutorial.description',
      canonical: `${siteConfig.siteUrl}/tutorial`,
      robots: 'index, follow',
    };
    const fixture = TestBed.createComponent(App);
    await fixture.componentInstance.ngOnInit();

    events$.next(new NavigationEnd(1, '/en/tutorial', '/en/tutorial'));

    expect(meta.clearJsonLd).toHaveBeenCalled();
    expect(meta.updateTitle).toHaveBeenCalledWith(`Tuto - ${siteConfig.name}`);
    expect(meta.updateDescription).toHaveBeenCalledWith('desc');
    expect(meta.updateCanonical).toHaveBeenCalled();
    const canonicalArg = meta.updateCanonical.calls.mostRecent().args[0];
    expect(canonicalArg).toContain('/en/tutorial');
    expect(meta.updateAlternates).toHaveBeenCalled();
    const alternates = meta.updateAlternates.calls.mostRecent().args[0];
    expect(alternates.some((a) => a.hreflang === 'x-default')).toBeTrue();
    expect(meta.updateShareImage).toHaveBeenCalledWith(null);
  });

  it('page noindex : retire le canonical et purge les alternates', async () => {
    configure('/en/admin');
    routeData = { titleKey: 'seo.admin.title', robots: 'noindex, nofollow' };
    const fixture = TestBed.createComponent(App);
    await fixture.componentInstance.ngOnInit();

    events$.next(new NavigationEnd(2, '/en/admin', '/en/admin'));

    expect(meta.updateAlternates).toHaveBeenCalledWith([]);
    expect(meta.removeCanonical).toHaveBeenCalled();
    expect(meta.updateCanonical).not.toHaveBeenCalled();
  });

  it('titre par défaut si la route n en fournit pas', async () => {
    configure('/en');
    routeData = { canonical: undefined };
    const fixture = TestBed.createComponent(App);
    await fixture.componentInstance.ngOnInit();
    events$.next(new NavigationEnd(3, '/en', '/en'));
    expect(meta.updateTitle).toHaveBeenCalledWith(siteConfig.name);
  });
});
