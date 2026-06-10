import { Injectable } from '@angular/core';
import { TranslateLoader, TranslationObject } from '@ngx-translate/core';
import { Observable, of } from 'rxjs';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

/**
 * Loader de traductions côté SSR : lit les catalogues JSON directement sur le
 * disque (synchrone, mis en cache process) au lieu d'un fetch HTTP relatif —
 * impossible côté serveur. Prérequis du rendu serveur des `<title>`/`<meta>`
 * traduits (feature 09, bloquant n°2).
 *
 * Ce fichier n'est importé que par `app.config.server.ts` (bundle Node) : les
 * imports `node:*` ne fuient jamais dans le bundle navigateur.
 */
@Injectable()
export class TranslateServerLoader implements TranslateLoader {
  /** Catalogues chargés une fois par process (les JSON sont immuables au runtime). */
  private static readonly cache = new Map<string, TranslationObject>();

  /** Répertoire des catalogues résolu une fois (dépend du mode dev/prod). */
  private static assetsDir: string | null | undefined;

  getTranslation(lang: string): Observable<TranslationObject> {
    const cached = TranslateServerLoader.cache.get(lang);
    if (cached) return of(cached);

    const dir = TranslateServerLoader.resolveAssetsDir();
    if (!dir) return of({});

    try {
      const raw = readFileSync(join(dir, `${lang}.json`), 'utf-8');
      const catalog = JSON.parse(raw) as TranslationObject;
      TranslateServerLoader.cache.set(lang, catalog);
      return of(catalog);
    } catch {
      // Catalogue absent/corrompu : on n'échoue pas le rendu, les clés serviront de repli.
      return of({});
    }
  }

  /**
   * Cherche le dossier des catalogues parmi les emplacements connus :
   * - build de prod lancé depuis la racine du projet front (`npm run serve:ssr`),
   * - build de prod lancé depuis `dist/pvzf-modding`,
   * - dev-server SSR (`ng serve`) : sources publiques du projet.
   */
  private static resolveAssetsDir(): string | null {
    if (this.assetsDir !== undefined) return this.assetsDir;

    const candidates = [
      join(process.cwd(), 'dist', 'pvzf-modding', 'browser', 'assets', 'i18n'),
      join(process.cwd(), 'browser', 'assets', 'i18n'),
      join(process.cwd(), 'public', 'assets', 'i18n'),
    ];

    this.assetsDir = candidates.find((dir) => existsSync(dir)) ?? null;
    return this.assetsDir;
  }
}
