import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { DonationComponent } from './donation.component';
import { DonationService } from '../../../services/request/payment/donation.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import {
  MONTHLY_PRESETS,
  ONESHOT_PRESETS,
  YEARLY_PRESETS,
} from '../../../config/donation.config';

describe('DonationComponent', () => {
  let fixture: ComponentFixture<DonationComponent>;
  let component: DonationComponent;
  let donation: jasmine.SpyObj<DonationService>;
  let toaster: jasmine.SpyObj<ToastService>;
  let isLogged: WritableSignal<boolean>;

  beforeEach(async () => {
    donation = jasmine.createSpyObj<DonationService>('DonationService', ['createCheckout']);
    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['error', 'success']);
    isLogged = signal(false);

    await TestBed.configureTestingModule({
      imports: [DonationComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        { provide: DonationService, useValue: donation },
        { provide: ToastService, useValue: toaster },
        { provide: AuthService, useValue: { isLoggedSignal: isLogged } as unknown as AuthService },
        { provide: LanguageService, useValue: { current: signal('ja') } as unknown as LanguageService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(DonationComponent);
    component = fixture.componentInstance;
    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
    fixture.detectChanges();
  });

  it('presets selon le type', () => {
    expect(component.presets()).toBe(ONESHOT_PRESETS);
    component.type.set('subscription_monthly');
    expect(component.presets()).toBe(MONTHLY_PRESETS);
    component.type.set('subscription_yearly');
    expect(component.presets()).toBe(YEARLY_PRESETS);
  });

  it('setType sélectionne le preset highlight', () => {
    component.setType('subscription_yearly');
    expect(component.type()).toBe('subscription_yearly');
    expect(component.amount()).toBe(YEARLY_PRESETS.find((p) => p.highlight)!.amount);
  });

  it('setPreset fixe le montant', () => {
    component.setPreset(42);
    expect(component.amount()).toBe(42);
  });

  it('onAmountInput n\'accepte que des nombres >= 0', () => {
    component.onAmountInput({ target: { value: '12.5' } } as unknown as Event);
    expect(component.amount()).toBe(12.5);
    component.onAmountInput({ target: { value: '-3' } } as unknown as Event);
    expect(component.amount()).toBe(12.5);
    component.onAmountInput({ target: { value: 'abc' } } as unknown as Event);
    expect(component.amount()).toBe(12.5);
  });

  it('label selon le type', () => {
    expect(component.label()).toBe('');
    component.type.set('subscription_monthly');
    expect(component.label()).toBe('payment.donation.perMonth');
    component.type.set('subscription_yearly');
    expect(component.label()).toBe('payment.donation.perYear');
  });

  it('submit : rejette un montant hors bornes', async () => {
    component.amount.set(0.5); // 50 cents < 100
    await component.submit();
    expect(toaster.error).toHaveBeenCalledWith('payment.donation.amountOutOfRange');
    expect(donation.createCheckout).not.toHaveBeenCalled();
  });

  it('submit : appelle createCheckout et redirige', async () => {
    // url '#' : assignation à window.location.href inoffensive (pas de navigation).
    donation.createCheckout.and.returnValue(of({ url: '#' }));
    component.amount.set(10);
    await component.submit();
    expect(donation.createCheckout).toHaveBeenCalledWith(
      jasmine.objectContaining({ amountCents: 1000, type: 'oneshot', language: 'ja' }),
    );
  });

  it('submit : email transmis si non connecté', async () => {
    donation.createCheckout.and.returnValue(of({ url: '#' }));
    isLogged.set(false);
    component.email.set('a@b.c');
    component.amount.set(5);
    await component.submit();
    expect(donation.createCheckout).toHaveBeenCalledWith(
      jasmine.objectContaining({ email: 'a@b.c' }),
    );
  });

  it('submit : anonyme sans e-mail -> email null (Stripe le demandera)', async () => {
    donation.createCheckout.and.returnValue(of({ url: '#' }));
    isLogged.set(false);
    component.email.set('   ');
    component.amount.set(5);
    await component.submit();
    expect(donation.createCheckout).toHaveBeenCalledWith(
      jasmine.objectContaining({ email: null }),
    );
  });

  it('submit : erreur -> toast + isLoading false', async () => {
    donation.createCheckout.and.returnValue(throwError(() => ({ error: { message: 'KO' } })));
    component.amount.set(5);
    await component.submit();
    expect(toaster.error).toHaveBeenCalledWith('KO');
    expect(component.isLoading()).toBeFalse();
  });
});
