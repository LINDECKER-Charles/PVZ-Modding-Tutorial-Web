import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController, TestRequest } from '@angular/common/http/testing';

import { ConfirmEmailComponent } from './confirm-email.component';
import { FormState } from '../../../services/forms/form-state';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('ConfirmEmailComponent', () => {
  let component: ConfirmEmailComponent;
  let fixture: ComponentFixture<ConfirmEmailComponent>;
  let httpMock: HttpTestingController;
  /** FormState est `protected` dans le composant : résolu via son injecteur. */
  let state: FormState;

  /** Déclenche ngOnInit (envoi automatique) et retourne la requête en attente. */
  const init = (): TestRequest => {
    fixture.detectChanges();
    return httpMock.expectOne((r) => r.url.endsWith('/api/user/send-verify'));
  };

  beforeEach(async () => {
    jasmine.clock().install();

    await TestBed.configureTestingModule({
      imports: [ConfirmEmailComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(ConfirmEmailComponent);
    component = fixture.componentInstance;
    state = fixture.debugElement.injector.get(FormState);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    jasmine.clock().uninstall();
    httpMock.verify();
  });

  it('should create', () => {
    init().flush({ message: 'sent' });
    expect(component).toBeTruthy();
  });

  it('envoie automatiquement l email et arme un cooldown de 30s en cas de succès', () => {
    init().flush({ message: 'sent' });

    expect(state.success()).toBe('sent');
    expect(state.loading()).toBeFalse();
    expect(component.cooldown()).toBe(30);

    jasmine.clock().tick(1000);
    expect(component.cooldown()).toBe(29);

    jasmine.clock().tick(30000);
    expect(component.cooldown()).toBe(0);
  });

  it('affiche le message d erreur backend et arme un cooldown court (10s) en cas d échec', () => {
    init().flush({ message: 'rate limited' }, { status: 429, statusText: 'Too Many Requests' });

    expect(state.error()).toBe('rate limited');
    expect(component.cooldown()).toBe(10);
  });

  it('replie sur la clé i18n quand l erreur backend n a pas de message', () => {
    init().flush(null, { status: 500, statusText: 'Server Error' });

    expect(state.error()).toBe('auth.confirmEmail.errorTooManyRequests');
  });

  it('resendEmail est bloqué pendant le cooldown puis renvoie après expiration', () => {
    init().flush({ message: 'sent' });
    expect(component.cooldown()).toBe(30);

    component.resendEmail();
    httpMock.expectNone((r) => r.url.endsWith('/api/user/send-verify'));

    jasmine.clock().tick(30000);
    expect(component.cooldown()).toBe(0);

    component.resendEmail();
    httpMock.expectOne((r) => r.url.endsWith('/api/user/send-verify')).flush({ message: 'again' });
    expect(state.success()).toBe('again');
  });
});
