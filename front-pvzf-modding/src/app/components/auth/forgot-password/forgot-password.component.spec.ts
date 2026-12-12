import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { ForgotPasswordComponent } from './forgot-password.component';
import { FormState } from '../../../services/forms/form-state';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('ForgotPasswordComponent', () => {
  let component: ForgotPasswordComponent;
  let fixture: ComponentFixture<ForgotPasswordComponent>;
  let httpMock: HttpTestingController;
  /** FormState est `protected` dans le composant : résolu via son injecteur. */
  let state: FormState;

  beforeEach(async () => {
    jasmine.clock().install();

    await TestBed.configureTestingModule({
      imports: [ForgotPasswordComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(ForgotPasswordComponent);
    component = fixture.componentInstance;
    state = fixture.debugElement.injector.get(FormState);
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => {
    jasmine.clock().uninstall();
    httpMock.verify();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('onSubmit POST l email saisi puis affiche le succès et arme 90s de cooldown', () => {
    component.email = 'user@test.local';
    component.onSubmit();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/security/send-reset-password'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ email: 'user@test.local' });
    req.flush({ message: 'ok' });

    expect(state.success()).toBe('auth.forgotPassword.successMessage');
    expect(state.error()).toBeNull();
    expect(component.cooldown()).toBe(90);

    jasmine.clock().tick(1000);
    expect(component.cooldown()).toBe(89);
  });

  it('échec : message d erreur + cooldown court (30s)', () => {
    spyOn(console, 'error');
    component.email = 'user@test.local';
    component.onSubmit();

    httpMock
      .expectOne((r) => r.url.includes('/api/security/send-reset-password'))
      .flush(null, { status: 429, statusText: 'Too Many Requests' });

    expect(state.error()).toBe('auth.forgotPassword.errorTooManyAttempts');
    expect(state.success()).toBeNull();
    expect(component.cooldown()).toBe(30);
    expect(console.error).toHaveBeenCalled();
  });

  it('un nouvel envoi réussi écrase l erreur précédente', () => {
    spyOn(console, 'error');
    component.email = 'user@test.local';

    component.onSubmit();
    httpMock
      .expectOne((r) => r.url.includes('/api/security/send-reset-password'))
      .flush(null, { status: 500, statusText: 'Server Error' });
    expect(state.error()).not.toBeNull();

    component.onSubmit();
    httpMock
      .expectOne((r) => r.url.includes('/api/security/send-reset-password'))
      .flush({ message: 'ok' });

    expect(state.error()).toBeNull();
    expect(state.success()).toBe('auth.forgotPassword.successMessage');
  });
});
