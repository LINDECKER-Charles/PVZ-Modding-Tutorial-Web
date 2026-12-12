import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { DonationHistoryComponent } from './donation-history.component';
import { DonationService } from '../../../services/request/payment/donation.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import { DonationSummary } from '../../../models/payment/donation.model';

function summary(p: Partial<DonationSummary>): DonationSummary {
  return {
    id: 1,
    amountCents: 500,
    currency: 'eur',
    type: 'oneshot',
    status: 'completed',
    createdAt: new Date().toISOString(),
    hasActiveSubscription: false,
    ...p,
  } as DonationSummary;
}

describe('DonationHistoryComponent', () => {
  let fixture: ComponentFixture<DonationHistoryComponent>;
  let component: DonationHistoryComponent;
  let donation: jasmine.SpyObj<DonationService>;
  let toaster: jasmine.SpyObj<ToastService>;

  async function setup(items: DonationSummary[]) {
    donation.getMyDonations.and.returnValue(of({ items, total: items.length, limit: 20, offset: 0 }));
    fixture = TestBed.createComponent(DonationHistoryComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(async () => {
    donation = jasmine.createSpyObj<DonationService>('DonationService', [
      'getMyDonations',
      'createPortalSession',
    ]);
    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['error']);

    await TestBed.configureTestingModule({
      imports: [DonationHistoryComponent, TranslateModule.forRoot()],
      providers: [
        provideHttpClient(withXhr()),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: DonationService, useValue: donation },
        { provide: ToastService, useValue: toaster },
        { provide: LanguageService, useValue: { current: signal('uk') } as unknown as LanguageService },
      ],
    }).compileComponents();

    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
  });

  it('charge les dons et calcule les agrégats', async () => {
    await setup([
      summary({ id: 1, amountCents: 500, status: 'completed', hasActiveSubscription: true }),
      summary({ id: 2, amountCents: 1000, status: 'completed' }),
      summary({ id: 3, amountCents: 200, status: 'failed' }),
    ]);
    expect(component.donations().length).toBe(3);
    expect(component.totalContributedCents()).toBe(1500);
    expect(component.completedCount()).toBe(2);
    expect(component.hasActiveSubscription()).toBeTrue();
    expect(component.loading()).toBeFalse();
  });

  it('gère l\'erreur de chargement', async () => {
    donation.getMyDonations.and.returnValue(throwError(() => new Error('boom')));
    fixture = TestBed.createComponent(DonationHistoryComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    expect(component.error()).toBe('payment.history.loadError');
    expect(component.loading()).toBeFalse();
  });

  it('openPortal redirige sur succès', async () => {
    await setup([]);
    donation.createPortalSession.and.returnValue(of({ url: '#' }));
    await component.openPortal();
    expect(donation.createPortalSession).toHaveBeenCalledWith({ language: 'uk' });
  });

  it('openPortal : erreur -> toast', async () => {
    await setup([]);
    donation.createPortalSession.and.returnValue(throwError(() => ({ error: { message: 'KO' } })));
    await component.openPortal();
    expect(toaster.error).toHaveBeenCalledWith('KO');
    expect(component.portalLoading()).toBeFalse();
  });

  it('typeLabel et statusLabel mappent vers les clés i18n', async () => {
    await setup([]);
    expect(component.typeLabel('subscription_monthly')).toBe('payment.donation.typeMonthly');
    expect(component.typeLabel('subscription_yearly')).toBe('payment.donation.typeYearly');
    expect(component.typeLabel('oneshot')).toBe('payment.donation.typeOneshot');
    expect(component.statusLabel('completed')).toBe('payment.history.statusCompleted');
    expect(component.statusLabel('pending')).toBe('payment.history.statusPending');
    expect(component.statusLabel('failed')).toBe('payment.history.statusFailed');
    expect(component.statusLabel('refunded')).toBe('payment.history.statusRefunded');
    expect(component.statusLabel('cancelled')).toBe('payment.history.statusCancelled');
  });
});
