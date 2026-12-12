import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { EditPasswordComponent } from './edit-password.component';
import { commonTestProviders } from '../../../../../testing/test-setup';
import { CURRENT_PASSWORD_INVALID } from '../../../../services/forms/current-password-error';

describe('EditPasswordComponent', () => {
  let component: EditPasswordComponent;
  let fixture: ComponentFixture<EditPasswordComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EditPasswordComponent],
      providers: [...commonTestProviders()]
    })
    .compileComponents();

    fixture = TestBed.createComponent(EditPasswordComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => httpMock.verify());

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('demande le mot de passe actuel (autocomplete current-password)', () => {
    const field: HTMLElement | null = fixture.nativeElement.querySelector('app-password-input#currentPassword');
    expect(field).not.toBeNull();
    expect(field?.getAttribute('autocomplete')).toBe('current-password');
  });

  it('envoie le mot de passe actuel avec le nouveau, puis vide les champs', () => {
    component.currentPassword = 'Old!Passw0rd12';
    component.password = 'New!Passw0rd12';
    component.confirmPassword = 'New!Passw0rd12';

    component.onSubmit();

    const req = httpMock.expectOne((r) => r.method === 'PATCH' && r.url.endsWith('/api/user'));
    expect(req.request.body).toEqual({ password: 'New!Passw0rd12', currentPassword: 'Old!Passw0rd12' });
    req.flush({});

    expect(component.currentPassword).toBe('');
    expect(component.password).toBe('');
  });

  it('affiche un message dédié quand le mot de passe actuel est refusé', () => {
    component.currentPassword = 'wrong';
    component.password = 'New!Passw0rd12';
    component.confirmPassword = 'New!Passw0rd12';

    component.onSubmit();

    httpMock
      .expectOne((r) => r.method === 'PATCH' && r.url.endsWith('/api/user'))
      .flush({ code: CURRENT_PASSWORD_INVALID }, { status: 400, statusText: 'Bad Request' });

    expect(component['state'].error()).toBe('profile.currentPassword.invalid');
  });
});
