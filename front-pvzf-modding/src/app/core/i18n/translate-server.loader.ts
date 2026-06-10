import { Injectable } from '@angular/core';
import { TranslateLoader, TranslationObject } from '@ngx-translate/core';
import { Observable, of } from 'rxjs';
import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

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
   * Cherche le dossier des catalogues parmi les emplacements connus, dans l'ordre :
   * - layout standard Angular SSR : `browser/` frère du dossier du bundle serveur
   *   (indépendant du cwd — couvre systemd avec WorkingDirectory=.../server),
   * - replis basés sur le cwd : racine du projet front (`npm run serve:ssr`),
   *   `dist/pvzf-modding`, dossier `server/` du dist, dev-server SSR (`ng serve`).
   */
  private static resolveAssetsDir(): string | null {
    if (this.assetsDir !== undefined) return this.assetsDir;

    const candidates: string[] = [];

    const moduleDir = this.resolveModuleDir();
    if (moduleDir) candidates.push(join(moduleDir, '..', 'browser', 'assets', 'i18n'));

    candidates.push(
      join(process.cwd(), 'dist', 'pvzf-modding', 'browser', 'assets', 'i18n'),
      join(process.cwd(), 'browser', 'assets', 'i18n'),
      join(process.cwd(), '..', 'browser', 'assets', 'i18n'),
      join(process.cwd(), 'public', 'assets', 'i18n'),
    );

    this.assetsDir = candidates.find((dir) => existsSync(dir)) ?? null;
    if (this.assetsDir === null) {
      // Échec silencieux interdit : le SSR rendrait les clés i18n brutes sans trace.
      console.warn(
        `[i18n] Aucun dossier de catalogues trouvé. Candidats testés : ${candidates.join(', ')}`,
      );
    }
    return this.assetsDir;
  }

  /** Dossier du module serveur ; null si `import.meta.url` n'est pas un chemin fichier (dev-server Vite). */
  private static resolveModuleDir(): string | null {
    try {
      return import.meta.dirname ?? dirname(fileURLToPath(import.meta.url));
    } catch {
      return null;
    }
  }
}
