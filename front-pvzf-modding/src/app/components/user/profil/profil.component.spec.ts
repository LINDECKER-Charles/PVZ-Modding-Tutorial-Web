import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, PLATFORM_ID } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { ProfilComponent } from './profil.component';
import { UserRequestService } from '../../../services/request/user/user-request.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { DonationService } from '../../../services/request/payment/donation.service';
import { UserModel } from '../../../models/user/user.model';

function userModel(over: Partial<UserModel> = {}): UserModel {
  return { id: 1, email: 'a@b.com', slug: 'duck', username: 'Ducky', ...over } as UserModel;
}

describe('ProfilComponent', () => {
  let component: ProfilComponent;
  let fixture: ComponentFixture<ProfilComponent>;

  let userReq: { getUser: jasmine.Spy; getUserPdp: jasmine.Spy; patchUserPdp: jasmine.Spy };
  let auth: { logout: jasmine.Spy };
  let toaster: { success: jasmine.Spy; error: jasmine.Spy };
  let donation: { getMyDonations: jasmine.Spy };

  function configure(platform: 'browser' | 'server' = 'browser'): void {
    userReq = {
      getUser: jasmine.createSpy('getUser').and.returnValue(of(userModel())),
      getUserPdp: jasmine.createSpy('getUserPdp').and.returnValue(of(new Blob(['x']))),
      patchUserPdp: jasmine.createSpy('patchUserPdp').and.returnValue(of(void 0)),
    };
    auth = { logout: jasmine.createSpy('logout') };
    toaster = { success: jasmine.createSpy('success'), error: jasmine.createSpy('error') };
    donation = {
      getMyDonations: jasmine
        .createSpy('getMyDonations')
        .and.returnValue(of({ items: [], total: 0 })),
    };

    TestBed.configureTestingModule({
      imports: [ProfilComponent, TranslateModule.forRoot()],
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(withXhr()),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: PLATFORM_ID, useValue: platform },
        { provide: UserRequestService, useValue: userReq },
        { provide: AuthService, useValue: auth },
        { provide: ToastService, useValue: toaster },
        { provide: DonationService, useValue: donation },
      ],
    });

    fixture = TestBed.createComponent(ProfilComponent);
    component = fixture.componentInstance;
    spyOn(URL, 'createObjectURL').and.returnValue('blob:1');
  }

  it('charge user + avatar au démarrage (browser)', () => {
    configure();
    fixture.detectChanges();
    expect(userReq.getUser).toHaveBeenCalled();
    expect(userReq.getUserPdp).toHaveBeenCalled();
    expect(component.user()?.slug).toBe('duck');
    expect(component.userImage()).toBe('blob:1');
    expect(component.loading()).toBeFalse();
  });

  it('sans photo uploadée : aucune requête d avatar (pas de 404), avatar par défaut', () => {
    configure();
    userReq.getUser.and.returnValue(of(userModel({ hasAvatar: false })));
    fixture.detectChanges();
    expect(userReq.getUserPdp).not.toHaveBeenCalled();
    expect(component.userImage()).toBeNull();
  });

  it('échec du chargement de la photo : avatar par défaut, sans erreur non gérée', () => {
    configure();
    userReq.getUserPdp.and.returnValue(throwError(() => new Error('404')));
    fixture.detectChanges();
    expect(userReq.getUserPdp).toHaveBeenCalled();
    expect(component.userImage()).toBeNull();
  });

  it('serveur (SSR) : aucun appel réseau', () => {
    configure('server');
    fixture.detectChanges();
    expect(userReq.getUser).not.toHaveBeenCalled();
    expect(userReq.getUserPdp).not.toHaveBeenCalled();
  });

  it('charge l abonnement actif si supporter', () => {
    configure();
    userReq.getUser.and.returnValue(of(userModel({ supporterSince: '2026-01-01' } as Partial<UserModel>)));
    donation.getMyDonations.and.returnValue(
      of({ items: [{ hasActiveSubscription: true, type: 'subscription_yearly' }], total: 1 }),
    );
    fixture.detectChanges();
    expect(donation.getMyDonations).toHaveBeenCalled();
    expect(component.activeSubscriptionType()).toBe('subscription_yearly');
    expect(component.subscriptionLabel()).toBe('profile.main.subscriptionYearly');
  });

  it('erreur de chargement utilisateur => message d erreur', () => {
    configure();
    userReq.getUser.and.returnValue(throwError(() => new Error('net')));
    fixture.detectChanges();
    expect(component.error()).toBe('profile.main.errorLoad');
    expect(component.loading()).toBeFalse();
  });

  it('subscriptionLabel null sans abonnement', () => {
    configure();
    fixture.detectChanges();
    expect(component.subscriptionLabel()).toBeNull();
  });

  describe('onFileSelected', () => {
    it('aucun fichier => no-op', () => {
      configure();
      fixture.detectChanges();
      component.onFileSelected({ target: { files: [] } } as unknown as Event);
      expect(userReq.patchUserPdp).not.toHaveBeenCalled();
    });

    it('succès : upload + toast', () => {
      configure();
      fixture.detectChanges();
      const file = new File(['x'], 'a.png');
      component.onFileSelected({ target: { files: [file] } } as unknown as Event);
      expect(userReq.patchUserPdp).toHaveBeenCalledWith(file);
      expect(toaster.success).toHaveBeenCalled();
    });

    it('échec : restaure l image précédente + toast erreur', () => {
      configure();
      fixture.detectChanges();
      const prev = component.userImage();
      userReq.patchUserPdp.and.returnValue(throwError(() => ({ error: { message: 'avatar-fail' } })));
      component.onFileSelected({ target: { files: [new File(['x'], 'a.png')] } } as unknown as Event);
      expect(toaster.error).toHaveBeenCalledWith('avatar-fail');
      expect(component.userImage()).toBe(prev);
    });
  });

  it('logout délègue à AuthService (browser)', () => {
    configure();
    fixture.detectChanges();
    component.logout();
    expect(auth.logout).toHaveBeenCalled();
  });

  describe('copySlug', () => {
    let clipboardDescriptor: PropertyDescriptor | undefined;

    function setClipboard(value: unknown): void {
      clipboardDescriptor = Object.getOwnPropertyDescriptor(navigator, 'clipboard');
      Object.defineProperty(navigator, 'clipboard', { value, configurable: true });
    }

    afterEach(() => {
      if (clipboardDescriptor) {
        Object.defineProperty(navigator, 'clipboard', clipboardDescriptor);
      } else {
        delete (navigator as { clipboard?: Clipboard }).clipboard;
      }
      clipboardDescriptor = undefined;
    });

    it('copie via clipboard et marque copié', async () => {
      configure();
      fixture.detectChanges();
      const writeText = jasmine.createSpy('writeText').and.resolveTo();
      setClipboard({ writeText });
      await component.copySlug();
      expect(writeText).toHaveBeenCalledWith('duck');
      expect(component.slugCopied()).toBeTrue();
      expect(toaster.success).toHaveBeenCalled();
    });

    it('toaste une erreur si l écriture échoue', async () => {
      configure();
      fixture.detectChanges();
      setClipboard({ writeText: () => Promise.reject(new Error('denied')) });
      await component.copySlug();
      expect(toaster.error).toHaveBeenCalled();
    });

    it('fallback execCommand si clipboard absent', async () => {
      configure();
      fixture.detectChanges();
      setClipboard(undefined);
      const exec = spyOn(document, 'execCommand').and.returnValue(true);
      await component.copySlug();
      expect(exec).toHaveBeenCalledWith('copy');
      expect(component.slugCopied()).toBeTrue();
    });

    it('no-op sans slug', async () => {
      configure();
      userReq.getUser.and.returnValue(of(userModel({ slug: '' })));
      fixture.detectChanges();
      await component.copySlug();
      expect(toaster.success).not.toHaveBeenCalled();
    });
  });
});
