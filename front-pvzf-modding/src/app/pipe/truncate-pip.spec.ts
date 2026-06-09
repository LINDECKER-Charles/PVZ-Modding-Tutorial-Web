import { TruncatePipe } from './truncate-pip';

describe('TruncatePipe', () => {
  let pipe: TruncatePipe;

  beforeEach(() => (pipe = new TruncatePipe()));

  it('null / undefined / vide -> chaine vide', () => {
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(undefined)).toBe('');
    expect(pipe.transform('')).toBe('');
  });

  it('en dessous de la limite : inchange', () => {
    expect(pipe.transform('short', 20)).toBe('short');
  });

  it('exactement la limite : inchange (pas d\'ellipse)', () => {
    expect(pipe.transform('abcde', 5)).toBe('abcde');
  });

  it('au dela de la limite : tronque + ellipse', () => {
    expect(pipe.transform('abcdef', 5)).toBe('abcde…');
  });

  it('limite par defaut a 20', () => {
    const long = 'a'.repeat(25);
    expect(pipe.transform(long)).toBe('a'.repeat(20) + '…');
  });
});
