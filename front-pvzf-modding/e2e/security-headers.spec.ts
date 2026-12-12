import { expect, test } from '@playwright/test';

/**
 * En-têtes posés par le serveur SSR (Express). Les en-têtes ajoutés par nginx
 * (nosniff, X-Frame-Options...) ne sont volontairement pas vérifiés : la suite
 * tourne aussi contre `ng serve`.
 */
test.describe('security headers (SSR)', () => {
  test('ne révèle pas la pile via X-Powered-By', async ({ request }) => {
    const response = await request.get('/en');

    expect(response.status()).toBe(200);
    expect(response.headers()['x-powered-by']).toBeUndefined();
  });

  test('pose une CSP stricte avec nonce', async ({ request }) => {
    const response = await request.get('/en');
    const csp = response.headers()['content-security-policy'];

    expect(csp, 'content-security-policy should be present').toBeTruthy();
    expect(csp).toContain("script-src 'self' 'nonce-");
    expect(csp).toContain("object-src 'none'");
    expect(csp).toContain("frame-ancestors 'none'");
    expect(csp).toContain("base-uri 'self'");
  });

  test('le nonce CSP change à chaque requête', async ({ request }) => {
    const nonceOf = async (): Promise<string | undefined> => {
      const response = await request.get('/en');
      return /'nonce-([^']+)'/.exec(response.headers()['content-security-policy'] ?? '')?.[1];
    };

    const first = await nonceOf();
    const second = await nonceOf();

    expect(first, 'first nonce should exist').toBeTruthy();
    expect(second, 'second nonce should exist').toBeTruthy();
    expect(second).not.toBe(first);
  });
});
