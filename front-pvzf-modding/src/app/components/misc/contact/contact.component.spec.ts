import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

// IMPORTANT : initialise AuthService AVANT le composant. Le graphe coeur contient un
// cycle ESM (abstract-request -> auth -> language -> i18n.service -> abstract-request) ;
// si le premier module évalué du cycle est un service `extends AbstractRequestService`,
// la classe de base n'est pas encore définie et tous les tokens du chunk restent undefined.
import '../../../services/request/auth.service';

import { ContactComponent } from './contact.component';
import { FormState } from '../../../services/forms/form-state';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('ContactComponent', () => {
  let component: ContactComponent;
  let fixture: ComponentFixture<ContactComponent>;
  let httpMock: HttpTestingController;
  /** FormState est `protected` dans le composant : on le résout via son injecteur. */
  let state: FormState;

  const fillValidForm = (): void => {
    component.onEmailInput('visitor@test.local');
    component.subject.set('A valid subject');
    component.message.set('A message long enough to pass validation.');
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ContactComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(ContactComponent);
    component = fixture.componentInstance;
    state = fixture.debugElement.injector.get(FormState);
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  // --- Validation -------------------------------------------------------------

  it('is invalid when empty and shows field errors only after a submit attempt', () => {
    expect(component.formInvalid()).toBeTrue();
    expect(fixture.nativeElement.querySelector('.field-error')).toBeNull();

    component.onSubmit();
    fixture.detectChanges();

    expect(component.submitAttempted()).toBeTrue();
    expect(fixture.nativeElement.querySelectorAll('.field-error').length).toBeGreaterThan(0);
  });

  it('rejects a malformed email', () => {
    fillValidForm();
    component.onEmailInput('not-an-email');
    expect(component.emailInvalid()).toBeTrue();
    expect(component.formInvalid()).toBeTrue();
  });

  it('rejects a too short subject and message', () => {
    fillValidForm();
    component.subject.set('ab'); // < 3
    expect(component.subjectInvalid()).toBeTrue();

    component.subject.set('A valid subject');
    component.message.set('short'); // < 10
    expect(component.messageInvalid()).toBeTrue();
  });

  it('does not call the API when the form is invalid', () => {
    component.onSubmit();
    httpMock.expectNone((req) => req.url.endsWith('/api/contact'));
  });

  // --- Soumission -------------------------------------------------------------

  it('posts the trimmed payload with an empty honeypot and shows success', () => {
    fillValidForm();
    component.subject.set('  A valid subject  ');
    component.onSubmit();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/contact'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      type: 'problem',
      email: 'visitor@test.local',
      subject: 'A valid subject',
      message: 'A message long enough to pass validation.',
      website: '',
    });

    req.flush({ success: true, message: 'ok' });
    fixture.detectChanges();

    expect(state.success()).toBeTruthy();
    expect(state.loading()).toBeFalse();
  });

  it('sends the selected request type', () => {
    fillValidForm();
    component.type.set('feedback');
    component.onSubmit();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/contact'));
    expect(req.request.body.type).toBe('feedback');
    req.flush({ success: true, message: 'ok' });
  });

  it('shows a rate-limit specific error on 429 and a generic one otherwise', () => {
    fillValidForm();
    component.onSubmit();
    httpMock
      .expectOne((r) => r.url.endsWith('/api/contact'))
      .flush(null, { status: 429, statusText: 'Too Many Requests' });
    expect(state.error()).toBe('contact.errorRateLimited');

    component.onSubmit();
    httpMock
      .expectOne((r) => r.url.endsWith('/api/contact'))
      .flush(null, { status: 500, statusText: 'Server Error' });
    expect(state.error()).toBe('contact.errorGeneric');
  });

  // --- Honeypot ---------------------------------------------------------------

  it('short-circuits to a fake success without any API call when the honeypot is filled', () => {
    fillValidForm();
    component.website.set('https://spam.example');
    component.onSubmit();

    httpMock.expectNone((req) => req.url.endsWith('/api/contact'));
    expect(state.success()).toBeTruthy();
  });

  it('renders the honeypot field off-screen and hidden from assistive tech', () => {
    const hp: HTMLElement | null = fixture.nativeElement.querySelector('.contact-hp');
    expect(hp).not.toBeNull();
    expect(hp!.getAttribute('aria-hidden')).toBe('true');
    const input = hp!.querySelector('input');
    expect(input!.getAttribute('tabindex')).toBe('-1');
    expect(input!.getAttribute('autocomplete')).toBe('off');
  });

  // --- Reset ------------------------------------------------------------------

  it('resets the form state for a new request after success', () => {
    fillValidForm();
    component.website.set('bot');
    component.onSubmit();
    expect(state.success()).toBeTruthy();

    component.resetForm();

    expect(state.success()).toBeNull();
    expect(component.subject()).toBe('');
    expect(component.message()).toBe('');
    expect(component.website()).toBe('');
    // L'email reste pré-rempli : seule la demande est réinitialisée.
    expect(component.email()).toBe('visitor@test.local');
  });
});
