import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';

import { ResetPasswordComponent } from './reset-password.component';
import { FormState } from '../../../services/forms/form-state';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('ResetPasswordComponent (sans token)', () => {
  let component: ResetPasswordComponent;
  let fixture: ComponentFixture<ResetPasswordComponent>;
  let httpMock: HttpTestingController;
  let state: FormState;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ResetPasswordComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(ResetPasswordComponent);
    component = fixture.componentInstance;
    state = fixture.debugElement.injector.get(FormState);
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => httpMock.verify());

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('onSumbit sans token : erreur dédiée, aucune requête', () => {
    component.password = 'NewPw!';
    component.confirmPassword = 'NewPw!';
    component.onSumbit();

    expect(state.error()).toBe('auth.resetPassword.errorNoToken');
    httpMock.expectNone((r) => r.url.includes('/api/security/reset-password'));
  });
});

describe('ResetPasswordComponent (avec token)', () => {
  let component: ResetPasswordComponent;
  let fixture: ComponentFixture<ResetPasswordComponent>;
  let httpMock: HttpTestingController;
  let state: FormState;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ResetPasswordComponent],
      providers: [
        ...commonTestProviders(),
        {
          provide: ActivatedRoute,
          // Jeton porté par le fragment du lien (#token=…), jamais envoyé au serveur.
          useValue: { snapshot: { fragment: 'token=tok-123', queryParamMap: convertToParamMap({}) } },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ResetPasswordComponent);
    component = fixture.componentInstance;
    state = fixture.debugElement.injector.get(FormState);
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => httpMock.verify());

  it('bloque la soumission quand les mots de passe divergent', () => {
    component.password = 'NewPw!';
    component.confirmPassword = 'Autre!';
    component.onSumbit();

    expect(component.passwordMismatch()).toBeTrue();
    httpMock.expectNone((r) => r.url.includes('/api/security/reset-password'));
  });

  it('POST token + nouveau mot de passe et bascule le lead en succès', () => {
    expect(component.leadKey).toBe('auth.resetPassword.lead');

    component.password = 'NewPw!';
    component.confirmPassword = 'NewPw!';
    component.onSumbit();

    expect(component.passwordMismatch()).toBeFalse();
    const req = httpMock.expectOne((r) => r.url.endsWith('/api/security/reset-password'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ token: 'tok-123', newPassword: 'NewPw!' });
    req.flush({ message: 'ok' });

    expect(state.success()).toBe('auth.resetPassword.successMessage');
    expect(component.leadKey).toBe('auth.resetPassword.leadSuccess');
  });

  it('échec API : message session invalide', () => {
    component.password = 'NewPw!';
    component.confirmPassword = 'NewPw!';
    component.onSumbit();

    httpMock
      .expectOne((r) => r.url.endsWith('/api/security/reset-password'))
      .flush(null, { status: 400, statusText: 'Bad Request' });

    expect(state.error()).toBe('auth.resetPassword.errorInvalidSession');
    expect(state.success()).toBeNull();
  });
});
