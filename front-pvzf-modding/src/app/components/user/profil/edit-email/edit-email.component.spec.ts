import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { EditEmailComponent } from './edit-email.component';
import { commonTestProviders } from '../../../../../testing/test-setup';
import { CURRENT_PASSWORD_INVALID } from '../../../../services/forms/current-password-error';

describe('EditEmailComponent', () => {
  let component: EditEmailComponent;
  let fixture: ComponentFixture<EditEmailComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EditEmailComponent],
      providers: [...commonTestProviders()]
    })
    .compileComponents();

    fixture = TestBed.createComponent(EditEmailComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('demande le mot de passe actuel (autocomplete current-password)', () => {
    const field: HTMLElement | null = fixture.nativeElement.querySelector('app-password-input#currentPassword');
    expect(field).not.toBeNull();
    expect(field?.getAttribute('autocomplete')).toBe('current-password');
  });

  it('envoie le mot de passe actuel avec la nouvelle adresse', () => {
    component.newEmail = 'new@test.local';
    component.currentPassword = 'Curr3nt!Passw0rd';

    component.submit();

    const req = httpMock.expectOne((r) => r.method === 'PATCH' && r.url.endsWith('/api/user'));
    expect(req.request.body).toEqual({ email: 'new@test.local', currentPassword: 'Curr3nt!Passw0rd' });
  });

  it('mot de passe actuel refusé : message dédié et nouvel essai possible', () => {
    component.newEmail = 'new@test.local';
    component.currentPassword = 'wrong';

    component.submit();

    httpMock
      .expectOne((r) => r.method === 'PATCH' && r.url.endsWith('/api/user'))
      .flush({ code: CURRENT_PASSWORD_INVALID }, { status: 400, statusText: 'Bad Request' });

    expect(component['state'].error()).toBe('profile.currentPassword.invalid');
    expect(component.submitted()).toBeFalse();
  });
});
