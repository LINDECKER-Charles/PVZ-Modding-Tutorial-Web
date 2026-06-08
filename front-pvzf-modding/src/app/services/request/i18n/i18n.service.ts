import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { LanguageDto } from '../../../models/i18n/i18n.model';

interface DetectResponse {
  language: string;
}

interface UpdateLanguageResponse {
  message: string;
  language: string;
}

@Injectable({
  providedIn: 'root',
})
export class I18nService extends AbstractRequestService {

  /** Langues supportées pour le switcher (public). */
  public getLanguages(): Observable<LanguageDto[]> {
    return this.httpGetNoAuth<LanguageDto[]>(API.i18n.languages);
  }

  /** Langue résolue côté serveur (cookie/query -> claim -> Accept-Language). */
  public detect(): Observable<DetectResponse> {
    return this.httpGetNoAuth<DetectResponse>(API.i18n.detect);
  }

  /** Persiste la préférence de langue sur le compte (authentifié). */
  public updateUserLanguage(language: string): Observable<UpdateLanguageResponse> {
    return this.httpPatch<UpdateLanguageResponse>(API.user.language, { language });
  }
}
