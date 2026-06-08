import { Injectable } from '@angular/core';
import { HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { SearchResult, SearchScope } from '../../../models/search/search.model';

@Injectable({
  providedIn: 'root',
})
export class SearchService extends AbstractRequestService {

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
    let params = new HttpParams().set('scope', scope);

    const trimmed = q.trim();
    if (trimmed.length > 0) params = params.set('q', trimmed);
    if (language) params = params.set('language', language);
    if (limit && limit > 0) params = params.set('limit', String(limit));

    return this.httpGet<SearchResult>(API.search.base, params);
  }
}
