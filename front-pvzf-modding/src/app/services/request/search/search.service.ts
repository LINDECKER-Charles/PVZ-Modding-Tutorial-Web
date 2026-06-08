import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { AbstractRequestService } from '../abstract-request.service';
import { SearchResult, SearchScope } from '../../../models/search/search.model';

@Injectable({
  providedIn: 'root',
})
export class SearchService extends AbstractRequestService {

  private readonly searchUrl = `${this.baseUrl}/search`;

  /**
   * Recherche unifiée (mini-cours + sujets + tags populaires).
   * `language` absent => le back filtre sur la langue de l'appelant.
   */
  public search(
    q: string,
    scope: SearchScope = 'all',
    language?: string,
    limit?: number,
  ): Observable<SearchResult> {
    const params = new URLSearchParams();

    const trimmed = q.trim();
    if (trimmed.length > 0) params.append('q', trimmed);
    params.append('scope', scope);
    if (language) params.append('language', language);
    if (limit && limit > 0) params.append('limit', String(limit));

    const qs = params.toString();
    return this.request<SearchResult>('GET', `${this.searchUrl}?${qs}`);
  }
}
