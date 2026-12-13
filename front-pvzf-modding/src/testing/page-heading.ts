/**
 * Contrat de titre d'une page : exactement un `h1` non vide et, si `<main>` déclare
 * `aria-labelledby`, l'id référencé désigne ce `h1` (pas d'id orphelin).
 * Renvoie les écarts (vide = conforme) sans dépendre du framework de test : `src/testing`
 * est compilé avec l'application, où les globales Jasmine n'existent pas.
 */
export function pageHeadingIssues(host: HTMLElement): string[] {
  const issues: string[] = [];
  const headings = host.querySelectorAll('h1');
  if (headings.length !== 1) issues.push(`${headings.length} h1 au lieu de 1`);
  if (headings.length > 0 && !headings[0].textContent?.trim()) issues.push('h1 vide');

  const labelledBy = host.querySelector('main')?.getAttribute('aria-labelledby');
  if (labelledBy && host.querySelector(`#${labelledBy}`) !== headings[0]) {
    issues.push(`aria-labelledby="${labelledBy}" ne désigne pas le h1`);
  }
  return issues;
}
