import { TestBed } from '@angular/core/testing';
import { RESPONSE_INIT } from '@angular/core';

import { ResponseStatusService } from './response-status.service';

describe('ResponseStatusService', () => {
  it('rendu serveur : pose le statut de la réponse', () => {
    const init: ResponseInit = { status: 200 };
    TestBed.configureTestingModule({ providers: [{ provide: RESPONSE_INIT, useValue: init }] });
    const service = TestBed.inject(ResponseStatusService);

    service.notFound();
    expect(init.status).toBe(404);
    service.unavailable();
    expect(init.status).toBe(503);
  });

  it('navigateur (pas de RESPONSE_INIT) : sans effet ni erreur', () => {
    TestBed.configureTestingModule({});
    const service = TestBed.inject(ResponseStatusService);
    expect(() => service.notFound()).not.toThrow();
  });
});
