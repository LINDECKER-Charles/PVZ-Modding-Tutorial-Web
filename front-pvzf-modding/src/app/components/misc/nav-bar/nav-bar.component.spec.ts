import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router } from '@angular/router';

import { NavBarComponent } from './nav-bar.component';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('NavBarComponent', () => {
  let component: NavBarComponent;
  let fixture: ComponentFixture<NavBarComponent>;

  /** Stub signal-first d'AuthService limité à la surface consommée par la barre. */
  let auth: {
    isFrozenSignal: ReturnType<typeof signal<boolean>>;
    frozenReasonSignal: ReturnType<typeof signal<string | null>>;
    isAdminSignal: ReturnType<typeof signal<boolean>>;
    isModeratorSignal: ReturnType<typeof signal<boolean>>;
    isLoggedSignal: ReturnType<typeof signal<boolean>>;
    logout: jasmine.Spy;
  };

  beforeEach(async () => {
    auth = {
      isFrozenSignal: signal(false),
      frozenReasonSignal: signal<string | null>(null),
      isAdminSignal: signal(false),
      isModeratorSignal: signal(false),
      isLoggedSignal: signal(false),
      logout: jasmine.createSpy('logout'),
    };

    await TestBed.configureTestingModule({
      imports: [NavBarComponent],
      providers: [
        ...commonTestProviders(),
        { provide: AuthService, useValue: auth },
        { provide: LanguageService, useValue: { current: () => 'en', languages: () => [] } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(NavBarComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    // L'effect du composant pose une classe sur <body> : nettoyage entre specs.
    document.body.classList.remove('nav-drawer-locked');
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('affiche les liens invité quand non connecté', () => {
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('nav.login');
    expect(text).toContain('nav.register');
    expect(text).not.toContain('nav.logout');
  });

  it('expose l accès Signalements aux modérateurs purs (desktop + drawer)', () => {
    expect(fixture.nativeElement.textContent as string).not.toContain('admin.nav.reports');

    auth.isModeratorSignal.set(true);
    fixture.detectChanges();

    const reportLinks = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLAnchorElement>('a[href*="/admin/reports"]'),
    );
    expect(reportLinks.length).toBeGreaterThan(0);
    expect(fixture.nativeElement.textContent as string).toContain('admin.nav.reports');
  });

  it('masque la nav Modération pour les admins (déjà couverte par leur dashboard)', () => {
    auth.isModeratorSignal.set(true);
    auth.isAdminSignal.set(true);
    fixture.detectChanges();

    const reportLinks = fixture.nativeElement.querySelectorAll('a[href*="/admin/reports"]');
    expect(reportLinks.length).toBe(0);
    expect(fixture.nativeElement.textContent as string).not.toContain('admin.nav.reports');
  });

  it('toggleDrawer ouvre puis ferme le tiroir et verrouille le scroll du body', () => {
    component.toggleDrawer();
    fixture.detectChanges();

    expect(component.drawerOpen()).toBeTrue();
    expect(document.body.classList.contains('nav-drawer-locked')).toBeTrue();

    component.closeDrawer();
    fixture.detectChanges();

    expect(component.drawerOpen()).toBeFalse();
    expect(document.body.classList.contains('nav-drawer-locked')).toBeFalse();
  });

  it('closeDrawer restaure le focus sur l élément actif avant ouverture', () => {
    const trigger = document.createElement('button');
    document.body.appendChild(trigger);
    trigger.focus();

    component.toggleDrawer();
    fixture.detectChanges();
    component.closeDrawer();

    expect(document.activeElement).toBe(trigger);
    trigger.remove();
  });

  it('Escape ferme le tiroir ouvert', () => {
    component.toggleDrawer();
    fixture.detectChanges();
    expect(component.drawerOpen()).toBeTrue();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();

    expect(component.drawerOpen()).toBeFalse();
  });

  it('onKeydown ignore les touches quand le tiroir est fermé', () => {
    const event = new KeyboardEvent('keydown', { key: 'Escape', cancelable: true });
    component.onKeydown(event);
    expect(event.defaultPrevented).toBeFalse();

    const tab = new KeyboardEvent('keydown', { key: 'Tab', cancelable: true });
    component.onKeydown(tab);
    expect(tab.defaultPrevented).toBeFalse();
  });

  it('piège le Tab dans le tiroir ouvert (boucle premier <-> dernier)', () => {
    component.toggleDrawer();
    fixture.detectChanges();

    const drawer: HTMLElement = fixture.nativeElement.querySelector('#nav-drawer');
    const focusables = Array.from(
      drawer.querySelectorAll<HTMLElement>('a[href], button:not([disabled])'),
    ).filter((el) => el.offsetParent !== null);

    if (focusables.length > 0) {
      const last = focusables[focusables.length - 1];
      last.focus();
      const event = new KeyboardEvent('keydown', { key: 'Tab', cancelable: true });
      component.onKeydown(event);
      expect(event.defaultPrevented).toBeTrue();
      expect(document.activeElement).toBe(focusables[0]);

      const shiftEvent = new KeyboardEvent('keydown', {
        key: 'Tab',
        shiftKey: true,
        cancelable: true,
      });
      component.onKeydown(shiftEvent);
      expect(shiftEvent.defaultPrevented).toBeTrue();
      expect(document.activeElement).toBe(last);
    } else {
      // Drawer sans élément focusable rendu (CSS masquant) : la garde courte-circuite.
      const event = new KeyboardEvent('keydown', { key: 'Tab', cancelable: true });
      component.onKeydown(event);
      expect(event.defaultPrevented).toBeFalse();
    }
  });

  it('logout délègue à AuthService et ferme le tiroir', () => {
    component.toggleDrawer();
    fixture.detectChanges();

    component.logout();

    expect(auth.logout).toHaveBeenCalled();
    expect(component.drawerOpen()).toBeFalse();
  });

  it('submitSearch navigue vers la recherche localisée avec la requête saisie', () => {
    const router = TestBed.inject(Router);
    const navigate = spyOn(router, 'navigate').and.resolveTo(true);

    const input = document.createElement('input');
    input.value = '  peashooter  ';
    const event = new Event('submit', { cancelable: true });

    component.submitSearch(event, input);

    expect(event.defaultPrevented).toBeTrue();
    expect(navigate).toHaveBeenCalledWith(['/', 'en', 'search'], {
      queryParams: { q: 'peashooter' },
    });
  });

  it('submitSearch sans requête navigue sans queryParams', () => {
    const router = TestBed.inject(Router);
    const navigate = spyOn(router, 'navigate').and.resolveTo(true);

    const input = document.createElement('input');
    input.value = '   ';
    component.submitSearch(new Event('submit', { cancelable: true }), input);

    expect(navigate).toHaveBeenCalledWith(['/', 'en', 'search'], {});
  });

  it('affiche le bandeau de gel avec ou sans motif', () => {
    auth.isFrozenSignal.set(true);
    fixture.detectChanges();

    let banner: HTMLElement | null = fixture.nativeElement.querySelector('.frozen-banner');
    expect(banner).not.toBeNull();
    expect(banner!.textContent).toContain('moderation.frozenBannerNoReason');

    auth.frozenReasonSignal.set('spam');
    fixture.detectChanges();

    banner = fixture.nativeElement.querySelector('.frozen-banner');
    expect(banner!.textContent).toContain('moderation.frozenBanner');
  });
});
