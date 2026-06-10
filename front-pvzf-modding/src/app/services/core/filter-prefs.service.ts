import { inject, Injectable, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';

/**
 * Préférences de filtres/réglages persistées par écran, namespacées sous
 * `pvzf.filters.<scope>` (ex. `pvzf.filters.forum`, `pvzf.filters.tutorial`).
 *
 * API volontairement générique et stable : un écran décrit la FORME de ses
 * préférences via l'objet `defaults` passé à `get()`, et n'écrit que des deltas
 * via `patch()`. Aucune connaissance des champs métier n'est codée ici, ce qui
 * permet à d'autres lots (ex. PP-F1, champ `status` du forum) d'enrichir un
 * scope sans toucher au service.
 *
 * Garanties :
 * - SSR-safe : tout accès `localStorage` est gardé par `isPlatformBrowser` ;
 *   côté serveur, `get()` renvoie `defaults` et `patch()` est un no-op.
 * - Parsing tolérant : JSON invalide / type inattendu -> retour aux `defaults`
 *   (pas de crash, réinitialisation douce de la clé).
 * - Forward-compatible : les champs persistés inconnus de `defaults` sont
 *   préservés en lecture (merge `defaults` <- stocké) ; les champs absents
 *   prennent la valeur par défaut.
 */
@Injectable({
  providedIn: 'root',
})
export class FilterPrefsService {

  /** Préfixe commun à toutes les clés de filtres. */
  private static readonly PREFIX = 'pvzf.filters.';

  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  /**
   * Lit les préférences d'un scope, fusionnées sur `defaults`.
   * - SSR / stockage indisponible / JSON invalide -> `defaults` (copie).
   * - Seules les clés déjà présentes dans `defaults` sont relues (les champs
   *   stockés hors schéma sont ignorés, ce qui réinitialise proprement
   *   d'éventuelles anciennes prefs corrélées sans planter).
   */
  public get<T extends object>(scope: string, defaults: T): T {
    if (!this.isBrowser) return { ...defaults };

    const raw = this.read(FilterPrefsService.PREFIX + scope);
    if (raw === null) return { ...defaults };

    let parsed: unknown;
    try {
      parsed = JSON.parse(raw);
    } catch {
      return { ...defaults };
    }

    if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) {
      return { ...defaults };
    }

    const stored = parsed as Record<string, unknown>;
    const result = { ...defaults };
    for (const key of Object.keys(defaults) as (keyof T & string)[]) {
      const value = stored[key];
      // On ne relit que les valeurs du même type primitif que le défaut, pour
      // ignorer silencieusement une pref corrompue/migrée plutôt que crasher.
      if (value !== undefined && typeof value === typeof defaults[key]) {
        result[key] = value as T[typeof key];
      }
    }
    return result;
  }

  /**
   * Applique un delta partiel sur le scope (merge non destructif).
   * Les champs hors `partial` déjà persistés sont conservés. No-op côté SSR.
   */
  public patch<T extends object>(scope: string, partial: Partial<T>): void {
    if (!this.isBrowser) return;

    const key = FilterPrefsService.PREFIX + scope;
    const current = this.readObject(key);
    const next = { ...current, ...partial };
    this.write(key, JSON.stringify(next));
  }

  /** Lit l'objet brut persisté (sans schéma), `{}` si absent/invalide. */
  private readObject(key: string): Record<string, unknown> {
    const raw = this.read(key);
    if (raw === null) return {};
    try {
      const parsed = JSON.parse(raw);
      return parsed && typeof parsed === 'object' && !Array.isArray(parsed)
        ? (parsed as Record<string, unknown>)
        : {};
    } catch {
      return {};
    }
  }

  private read(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  private write(key: string, value: string): void {
    try {
      localStorage.setItem(key, value);
    } catch {
      /* stockage indisponible (mode privé) : on ignore */
    }
  }
}
