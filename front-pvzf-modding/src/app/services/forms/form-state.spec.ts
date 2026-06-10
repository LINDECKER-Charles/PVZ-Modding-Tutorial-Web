import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { FormState } from './form-state';

describe('FormState', () => {
  let state: FormState;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [FormState] });
    state = TestBed.inject(FormState);
  });

  it('etat initial null/false', () => {
    expect(state.error()).toBeNull();
    expect(state.success()).toBeNull();
    expect(state.loading()).toBeFalse();
  });

  it('reset remet tout a zero', () => {
    state.error.set('e');
    state.success.set('s');
    state.loading.set(true);
    state.reset();
    expect(state.error()).toBeNull();
    expect(state.success()).toBeNull();
    expect(state.loading()).toBeFalse();
  });

  it('run : succes -> onSuccess + successMessage + loading false', () => {
    const onSuccess = jasmine.createSpy('onSuccess');
    let value: number | undefined;

    state.run(of(42), { onSuccess, successMessage: 'ok' }).subscribe((v) => (value = v));

    expect(value).toBe(42);
    expect(onSuccess).toHaveBeenCalledWith(42);
    expect(state.success()).toBe('ok');
    expect(state.error()).toBeNull();
    expect(state.loading()).toBeFalse();
  });

  it('run : reset error/success a la souscription', () => {
    state.error.set('vieux');
    state.success.set('vieux');
    state.run(of(1)).subscribe();
    expect(state.error()).toBeNull();
    expect(state.success()).toBe(null);
  });

  it('run : erreur -> errorMessage, re-throw, loading false', () => {
    let caught: unknown;
    state
      .run(throwError(() => new Error('boom')), { errorMessage: 'echec' })
      .subscribe({ error: (e) => (caught = e) });

    expect(state.error()).toBe('echec');
    expect(state.success()).toBeNull();
    expect(state.loading()).toBeFalse();
    expect((caught as Error).message).toBe('boom');
  });

  it('run : mapError prioritaire sur errorMessage', () => {
    state
      .run(throwError(() => new Error('boom')), {
        errorMessage: 'fallback',
        mapError: (e) => `mapped:${(e as Error).message}`,
      })
      .subscribe({ error: () => {} });

    expect(state.error()).toBe('mapped:boom');
  });

  it('run : sans message d\'erreur -> error reste null', () => {
    state.run(throwError(() => new Error('boom'))).subscribe({ error: () => {} });
    expect(state.error()).toBeNull();
  });
});
