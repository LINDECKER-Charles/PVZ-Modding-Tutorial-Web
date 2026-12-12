import { Injector, runInInjectionContext, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { AuthService } from './auth.service';
import { ViewerReload, reloadOnViewerChange } from './viewer-reload';

describe('reloadOnViewerChange', () => {
  const logged = signal(false);
  const moddeur = signal(false);
  const ready = signal(false);
  let reload: jasmine.Spy;
  let viewer: ViewerReload;

  beforeEach(() => {
    logged.set(false);
    moddeur.set(false);
    ready.set(false);
    TestBed.configureTestingModule({
      providers: [
        {
          provide: AuthService,
          useValue: { isLoggedSignal: logged, isModdeurSignal: moddeur, isReadySignal: ready },
        },
      ],
    });
    reload = jasmine.createSpy('reload').and.callFake(() => viewer.capture());
    viewer = runInInjectionContext(TestBed.inject(Injector), () => reloadOnViewerChange(reload));
  });

  it('ne recharge rien tant qu aucun chargement n a été capturé', () => {
    logged.set(true);
    ready.set(true);
    TestBed.tick();
    expect(reload).not.toHaveBeenCalled();
  });

  it('capture renvoie le lecteur courant', () => {
    logged.set(true);
    moddeur.set(true);
    expect(viewer.capture()).toEqual({ logged: true, moddeur: true });
  });

  it('session restaurée après le premier chargement : un seul rechargement', () => {
    viewer.capture();
    logged.set(true);
    moddeur.set(true);
    ready.set(true);
    TestBed.tick();
    TestBed.tick();
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('attend que le statut de session soit tranché', () => {
    viewer.capture();
    logged.set(true);
    TestBed.tick();
    expect(reload).not.toHaveBeenCalled();
    ready.set(true);
    TestBed.tick();
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('lecteur inchangé après un état transitoire : aucun rechargement', () => {
    logged.set(true);
    ready.set(true);
    viewer.capture();
    logged.set(false);
    ready.set(false);
    TestBed.tick();
    logged.set(true);
    ready.set(true);
    TestBed.tick();
    expect(reload).not.toHaveBeenCalled();
  });

  it('déconnexion : recharge pour le lecteur anonyme', () => {
    logged.set(true);
    ready.set(true);
    viewer.capture();
    logged.set(false);
    TestBed.tick();
    expect(reload).toHaveBeenCalledTimes(1);
  });
});
