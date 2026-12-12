import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, RESPONSE_INIT } from '@angular/core';

import { NotFoundComponent } from './not-found.component';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('NotFoundComponent', () => {
  let init: ResponseInit;

  beforeEach(() => {
    init = { status: 200 };
    TestBed.configureTestingModule({
      imports: [NotFoundComponent],
      providers: [
        provideZonelessChangeDetection(),
        ...commonTestProviders(),
        { provide: RESPONSE_INIT, useValue: init },
      ],
    });
  });

  it('pose un vrai statut 404 sur le rendu serveur', () => {
    TestBed.createComponent(NotFoundComponent);
    expect(init.status).toBe(404);
  });

  it('un seul h1 et des liens crawlables vers les rubriques principales', async () => {
    const fixture = TestBed.createComponent(NotFoundComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelectorAll('h1').length).toBe(1);
    const hrefs = Array.from(el.querySelectorAll('nav a')).map((a) => a.getAttribute('href'));
    expect(hrefs.length).toBe(3);
    expect(hrefs.every((href) => !!href)).toBeTrue();
  });
});
