import { HttpClient, HttpResponse } from '@angular/common/http';
import { inject, Injectable, PLATFORM_ID } from '@angular/core';
import { DOCUMENT, isPlatformBrowser } from '@angular/common';
import { Observable, of } from 'rxjs';
import { map } from 'rxjs/operators';

import { environment } from '../../../../environments/environment';
import { API } from '../api-endpoints';
import {
  ImportMode,
  ImportPreview,
  ImportReport,
} from '../../../models/tutorial/tutorial.model';

/**
 * Transfert de modules (export/import) — réservé MODDER+ (la policy est appliquée
 * côté back, le front masque les entrées si `!isModdeurSignal()`).
 *
 * Hors `AbstractRequestService` car l'export nécessite un blob + lecture d'en-tête
 * (`observe: 'response'`), non exposé par les helpers CRUD du service abstrait.
 * `withCredentials` est conservé pour le cookie de session.
 */
@Injectable({ providedIn: 'root' })
export class ModuleTransferService {
  private readonly http = inject(HttpClient);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly document = inject(DOCUMENT);

  private readonly baseUrl = environment.apiUrl + '/api';

  /**
   * Récupère l'archive zip du module et déclenche le téléchargement (browser only).
   * Le nom de fichier provient de l'en-tête `Content-Disposition`, sinon `module-{id}.zip`.
   * No-op côté SSR.
   */
  public exportModule(moduleId: number, withTranslations: boolean): Observable<void> {
    if (!isPlatformBrowser(this.platformId)) {
      return of(void 0);
    }

    const url =
      `${this.baseUrl}${API.tutorialModules.export(moduleId)}` +
      `?withTranslations=${withTranslations ? 'true' : 'false'}`;

    return this.http
      .get(url, {
        observe: 'response',
        responseType: 'blob',
        withCredentials: true,
      })
      .pipe(
        map((response: HttpResponse<Blob>) => {
          const blob = response.body;
          if (!blob) return;
          const filename =
            this.filenameFromDisposition(response.headers.get('Content-Disposition')) ??
            `module-${moduleId}.zip`;
          this.triggerDownload(blob, filename);
        }),
      );
  }

  /** Inspecte une archive (schéma, compatibilité, modules, médias) sans écriture. */
  public importPreview(file: File): Observable<ImportPreview> {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<ImportPreview>(
      `${this.baseUrl}${API.tutorialModules.importPreview}`,
      form,
      { withCredentials: true },
    );
  }

  /** Import transactionnel d'une archive ; renvoie le rapport (créé/màj, médias, warnings). */
  public importModule(file: File, mode: ImportMode): Observable<ImportReport> {
    const form = new FormData();
    form.append('file', file);
    form.append('mode', mode);
    return this.http.post<ImportReport>(
      `${this.baseUrl}${API.tutorialModules.import}`,
      form,
      { withCredentials: true },
    );
  }

  /** Extrait le filename d'un en-tête `Content-Disposition` (RFC 5987 `filename*` prioritaire). */
  private filenameFromDisposition(header: string | null): string | null {
    if (!header) return null;

    const utf8 = /filename\*=(?:UTF-8'')?([^;]+)/i.exec(header);
    if (utf8?.[1]) {
      try {
        return decodeURIComponent(utf8[1].trim().replace(/^"|"$/g, ''));
      } catch {
        // fallback sur la forme ASCII ci-dessous
      }
    }

    const ascii = /filename="?([^";]+)"?/i.exec(header);
    return ascii?.[1]?.trim() ?? null;
  }

  /** Crée un object URL et simule un clic `<a download>`, puis révoque l'URL. */
  private triggerDownload(blob: Blob, filename: string): void {
    const objectUrl = URL.createObjectURL(blob);
    const anchor = this.document.createElement('a');
    anchor.href = objectUrl;
    anchor.download = filename;
    anchor.rel = 'noopener';
    this.document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    URL.revokeObjectURL(objectUrl);
  }
}
