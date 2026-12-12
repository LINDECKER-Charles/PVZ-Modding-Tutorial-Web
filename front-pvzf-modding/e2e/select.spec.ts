import { expect, test, type Page } from '@playwright/test';
import { WCAG_AA_TAGS, forceTheme, formatViolations, gotoReady, runAxe, type ThemeMode } from './helpers';

/**
 * Liste déroulante partagée `app-select`, éprouvée sur le sélecteur de langue
 * du bandeau : présent sur toutes les pages, sans backend (repli statique des
 * langues), avec filtre. Couvre clavier, pointeur, tactile et axe panneau ouvert.
 */

const PAGE = '/en/about';

function languageTrigger(page: Page) {
  return page.getByTestId('lang-select').getByRole('combobox');
}

async function open(page: Page, theme: ThemeMode = 'light'): Promise<void> {
  await forceTheme(page, theme);
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await gotoReady(page, PAGE);
}

test.describe('app-select (sélecteur de langue)', () => {
  test('clavier : ouvre, filtre, valide à l\'Entrée et change de langue', async ({ page }) => {
    await open(page);
    const trigger = languageTrigger(page);
    await expect(trigger).toHaveAttribute('aria-expanded', 'false');

    await trigger.focus();
    await page.keyboard.press('ArrowDown');
    await expect(trigger).toHaveAttribute('aria-expanded', 'true');
    const listbox = page.getByRole('listbox');
    await expect(listbox).toBeVisible();
    await expect(trigger).toHaveAttribute('aria-controls', (await listbox.getAttribute('id'))!);

    const filter = page.getByRole('combobox', { name: 'Filter options' });
    await expect(filter).toBeFocused();
    await expect(page.getByRole('option', { name: 'English' })).toHaveAttribute('aria-selected', 'true');

    await page.keyboard.type('fran');
    await expect(page.getByRole('option')).toHaveCount(1);
    await page.keyboard.press('Enter');

    await expect(page).toHaveURL(/\/fr(\/|$)/);
    await expect(listbox).toBeHidden();
    await expect(trigger).toHaveAttribute('aria-expanded', 'false');
    await expect(trigger).toContainText('Français');
  });

  test('clavier : les flèches pilotent aria-activedescendant, Échap rend le focus', async ({ page }) => {
    await open(page);
    const trigger = languageTrigger(page);
    await trigger.focus();
    await page.keyboard.press('Enter');

    const filter = page.getByRole('combobox', { name: 'Filter options' });
    await expect(filter).toBeFocused();
    const first = (await filter.getAttribute('aria-activedescendant'))!;
    await expect(page.locator(`[id="${first}"]`)).toHaveAttribute('aria-selected', 'true');
    await page.keyboard.press('ArrowDown');
    await expect(filter).not.toHaveAttribute('aria-activedescendant', first);
    const next = await filter.getAttribute('aria-activedescendant');
    await expect(page.locator(`[id="${next}"]`)).toHaveAttribute('role', 'option');

    await page.keyboard.press('Escape');
    await expect(page.getByRole('listbox')).toBeHidden();
    await expect(trigger).toBeFocused();
    await expect(page).toHaveURL(/\/en(\/|$)/);
  });

  test('pointeur : clic extérieur ferme, clic sur une option sélectionne', async ({ page, isMobile }) => {
    test.skip(isMobile, 'parcours souris');
    await open(page);
    const trigger = languageTrigger(page);

    await trigger.click();
    await expect(page.getByRole('listbox')).toBeVisible();
    await page.locator('main h1').first().click();
    await expect(page.getByRole('listbox')).toBeHidden();

    await trigger.click();
    await page.getByRole('option', { name: 'Español' }).click();
    await expect(page).toHaveURL(/\/es(\/|$)/);
  });

  test('tactile : l\'ouverture ne force pas le clavier virtuel', async ({ page, isMobile }) => {
    test.skip(!isMobile, 'parcours tactile');
    await open(page);
    const trigger = languageTrigger(page);

    await trigger.tap();
    await expect(page.getByRole('listbox')).toBeVisible();
    await expect(page.getByRole('combobox', { name: 'Filter options' })).not.toBeFocused();

    const option = page.getByRole('option', { name: 'Español' });
    const box = (await option.boundingBox())!;
    expect(box.height).toBeGreaterThanOrEqual(40);
    await option.tap();
    await expect(page).toHaveURL(/\/es(\/|$)/);
  });

  for (const theme of ['light', 'dark'] as const) {
    test(`axe : panneau ouvert sans violation sérieuse (${theme})`, async ({ page }) => {
      await open(page, theme);
      await languageTrigger(page).click();
      await expect(page.getByRole('listbox')).toBeVisible();

      const violations = await runAxe(page, {
        tags: WCAG_AA_TAGS,
        include: ['.cdk-overlay-container', 'app-language-switcher'],
        impacts: ['serious', 'critical'],
      });
      expect(violations, formatViolations(violations)).toEqual([]);
    });
  }
});
