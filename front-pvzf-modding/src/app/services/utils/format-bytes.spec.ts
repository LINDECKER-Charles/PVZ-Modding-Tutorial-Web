import { formatBytes } from './format-bytes';

describe('formatBytes', () => {
  it('formate en unités lisibles, base 1024', () => {
    expect(formatBytes(0)).toBe('0 o');
    expect(formatBytes(null)).toBe('0 o');
    expect(formatBytes(512)).toBe('512 o');
    expect(formatBytes(2048)).toBe('2.0 Ko');
    expect(formatBytes(5 * 1024 * 1024)).toBe('5.0 Mo');
  });
});
