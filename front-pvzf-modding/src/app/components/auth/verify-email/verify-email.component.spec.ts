import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';

import { VerifyEmailComponent } from './verify-email.component';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('VerifyEmailComponent (sans token)', () => {
  let component: VerifyEmailComponent;
  let fixture: ComponentFixture<VerifyEmailComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [VerifyEmailComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(VerifyEmailComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => httpMock.verify());

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('sans token : erreur dédiée, fin du chargement, aucune requête', () => {
    expect(component.loading()).toBeFalse();
    expect(component.errorMessage()).toBe('auth.verifyEmail.errorNoToken');
    expect(component.successMessage()).toBeNull();
    httpMock.expectNone((r) => r.url.includes('/api/user/verify'));
  });
});

describe('VerifyEmailComponent (avec token)', () => {
  let component: VerifyEmailComponent;
  let fixture: ComponentFixture<VerifyEmailComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [VerifyEmailComponent],
      providers: [
        ...commonTestProviders(),
        {
          provide: ActivatedRoute,
          // Jeton porté par le fragment du lien (#token=…), jamais envoyé au serveur.
          useValue: { snapshot: { fragment: 'token=tok-123', queryParamMap: convertToParamMap({}) } },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(VerifyEmailComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => httpMock.verify());

  it('vérifie le token au chargement et affiche le message de succès', () => {
    expect(component.loading()).toBeTrue();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/verify'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ token: 'tok-123' });
    req.flush({ message: 'verified' });

    expect(component.loading()).toBeFalse();
    expect(component.successMessage()).toBe('verified');
    expect(component.errorMessage()).toBeNull();
  });

  it('échec avec message backend : affiche ce message', () => {
    httpMock
      .expectOne((r) => r.url.includes('/api/user/verify'))
      .flush({ message: 'token expiré' }, { status: 400, statusText: 'Bad Request' });

    expect(component.loading()).toBeFalse();
    expect(component.errorMessage()).toBe('token expiré');
    expect(component.successMessage()).toBeNull();
  });

  it('échec sans message backend : replie sur la clé générique', () => {
    httpMock
      .expectOne((r) => r.url.includes('/api/user/verify'))
      .flush(null, { status: 500, statusText: 'Server Error' });

    expect(component.errorMessage()).toBe('auth.verifyEmail.errorGeneric');
  });
});
