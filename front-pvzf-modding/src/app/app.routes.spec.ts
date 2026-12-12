import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Route, Router, provideRouter } from '@angular/router';

import { routes } from './app.routes';

@Component({ template: '' })
class StubPage {}

describe('routes', () => {
  const localized = (path: string): Route | undefined =>
    routes.find((r) => r.path === ':lang')?.children?.find((r) => r.path === path);

  it('ancien lien de notification /topics/:slug : redirigé vers la fiche du sujet, fragment conservé', async () => {
    const legacy = localized('topics/:slug');
    expect(legacy).toBeDefined();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: ':lang', children: [legacy!, { path: 'forum/:slug', component: StubPage }] }]),
      ],
    });
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/fr/topics/mon-sujet#c12');

    expect(router.url).toBe('/fr/forum/mon-sujet#c12');
  });
});
