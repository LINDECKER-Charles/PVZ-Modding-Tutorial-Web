import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable, PLATFORM_ID } from '@angular/core';
import { Router } from '@angular/router';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { isPlatformBrowser } from '@angular/common';

/** Valeur scalaire admise dans un objet de query params (les `null`/`undefined` sont ignorés). */
export type QueryParamValue = string | number | boolean | null | undefined;

/** Query params acceptés par les helpers CRUD : soit un `HttpParams`, soit un objet plat. */
export type QueryParams = HttpParams | Record<string, QueryParamValue>;

@Injectable({
  providedIn: 'root'
})
export abstract class AbstractRequestService {

  protected baseUrl = environment.apiUrl + "/api";

  protected http: HttpClient = inject(HttpClient);
  protected router: Router = inject(Router);
  protected platformId = inject(PLATFORM_ID);

  protected request<T>(
    method: string,
    url: string,
    body?: unknown
  ): Observable<T>;

    protected request(
      method: string,
      url: string,
      body: unknown,
      responseType: 'blob'
    ): Observable<Blob>;

    protected request(
      method: string,
      url: string,
      body?: unknown,
      responseType: 'json' | 'blob' = 'json'
    ): Observable<unknown> {

      return this.http.request(method, url, {
        body,
        responseType,
        withCredentials: true
      });
    }

    protected requestNoAuth<T>(
      method: string,
      url: string,
      body?: unknown
    ): Observable<T> {

      if (!isPlatformBrowser(this.platformId)) {
        return new Observable<T>();
      }

      return this.http.request<T>(method, url, {
        body,
        withCredentials: true
      });
    }

    // ------------------------------------------------------------------
    // Helpers CRUD typés (verbe HTTP + assemblage d'URL factorisés).
    // `path` est RELATIF à `baseUrl` (qui contient déjà `/api`).
    // Préfixe `http*` pour éviter toute collision avec des méthodes
    // métier homonymes (`delete(id)`, `patch(...)`) des services enfants.
    // ------------------------------------------------------------------

    protected httpGet<T>(path: string, params?: QueryParams): Observable<T> {
      return this.request<T>('GET', this.buildUrl(path, params));
    }

    /**
     * GET qui contourne le cache de transfert SSR : la réponse reflète la session du
     * navigateur, jamais le rendu serveur anonyme (revalidation d'une donnée propre au lecteur).
     */
    protected httpGetFresh<T>(path: string, params?: QueryParams): Observable<T> {
      return this.http.get<T>(this.buildUrl(path, params), { withCredentials: true, transferCache: false });
    }

    protected httpPost<T>(path: string, body?: unknown): Observable<T> {
      return this.request<T>('POST', this.buildUrl(path), body);
    }

    protected httpPut<T>(path: string, body?: unknown): Observable<T> {
      return this.request<T>('PUT', this.buildUrl(path), body);
    }

    protected httpPatch<T>(path: string, body?: unknown): Observable<T> {
      return this.request<T>('PATCH', this.buildUrl(path), body);
    }

    protected httpDelete<T>(path: string, params?: QueryParams): Observable<T> {
      return this.request<T>('DELETE', this.buildUrl(path, params));
    }

    /** Variante SSR-safe pour les endpoints publics (cf. `requestNoAuth`). */
    protected httpGetNoAuth<T>(path: string, params?: QueryParams): Observable<T> {
      return this.requestNoAuth<T>('GET', this.buildUrl(path, params));
    }

    /** Variante SSR-safe pour les endpoints publics (cf. `requestNoAuth`). */
    protected httpPostNoAuth<T>(path: string, body?: unknown): Observable<T> {
      return this.requestNoAuth<T>('POST', this.buildUrl(path), body);
    }

    /**
     * Construit l'URL absolue à partir d'un chemin relatif et de query params optionnels.
     * Unifie les patterns historiques (concat string / URLSearchParams / join manuel) :
     * accepte un `HttpParams` ou un objet plat, ignore les `null`/`undefined`.
     */
    private buildUrl(path: string, params?: QueryParams): string {
      const qs = this.toQueryString(params);
      return `${this.baseUrl}${path}${qs ? `?${qs}` : ''}`;
    }

    private toQueryString(params?: QueryParams): string {
      if (!params) {
        return '';
      }

      if (params instanceof HttpParams) {
        return params.toString();
      }

      const search = new URLSearchParams();
      for (const [key, value] of Object.entries(params)) {
        if (value === null || value === undefined) {
          continue;
        }
        search.append(key, String(value));
      }
      return search.toString();
    }
}
