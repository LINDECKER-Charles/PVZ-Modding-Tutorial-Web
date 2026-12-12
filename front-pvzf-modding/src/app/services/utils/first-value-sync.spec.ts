import { EMPTY, EmptyError, of, Subject, throwError } from 'rxjs';
import { firstValueSync } from './first-value-sync';

describe('firstValueSync', () => {
  it('rend la valeur directement quand la source émet de façon synchrone', () => {
    expect(firstValueSync(of(42))).toBe(42);
  });

  it('ne garde que la première valeur et se désabonne', () => {
    const source = new Subject<number>();
    const pending = firstValueSync(source);
    source.next(1);
    source.next(2);
    expect(source.observed).toBeFalse();
    return expectAsync(pending as Promise<number>).toBeResolvedTo(1);
  });

  it('rend une promesse quand la source émet plus tard', async () => {
    const source = new Subject<string>();
    const pending = firstValueSync(source);
    expect(pending).toBeInstanceOf(Promise);
    source.next('later');
    await expectAsync(pending as Promise<string>).toBeResolvedTo('later');
  });

  it('relance de façon synchrone une erreur synchrone', () => {
    const boom = new Error('boom');
    expect(() => firstValueSync(throwError(() => boom))).toThrow(boom);
  });

  it('rejette la promesse sur une erreur asynchrone', async () => {
    const source = new Subject<number>();
    const pending = firstValueSync(source);
    source.error(new Error('late'));
    await expectAsync(pending as Promise<number>).toBeRejectedWithError('late');
  });

  it('échoue en EmptyError si la source se termine sans valeur', () => {
    expect(() => firstValueSync(EMPTY)).toThrowError(EmptyError);
  });
});
