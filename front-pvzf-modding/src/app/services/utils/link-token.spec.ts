import { convertToParamMap } from '@angular/router';

import { linkToken } from './link-token';

describe('linkToken', () => {
  it('lit le jeton dans le fragment, décodé', () => {
    expect(linkToken({ fragment: 'token=abc%2Fdef+gh', queryParamMap: convertToParamMap({}) })).toBe('abc/def gh');
  });

  it('préfère le fragment à la requête', () => {
    expect(linkToken({ fragment: 'token=frag', queryParamMap: convertToParamMap({ token: 'query' }) })).toBe('frag');
  });

  it('lit encore la forme ?token= des liens déjà envoyés', () => {
    expect(linkToken({ fragment: null, queryParamMap: convertToParamMap({ token: 'legacy' }) })).toBe('legacy');
  });

  it('renvoie null sans jeton', () => {
    expect(linkToken({ fragment: 'section', queryParamMap: convertToParamMap({}) })).toBeNull();
  });
});
