import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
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

  private readonly i18nUrl = `${this.baseUrl}/i18n`;

  /** Langues supportées pour le switcher (public). */
  public getLanguages(): Observable<LanguageDto[]> {
    return this.requestNoAuth<LanguageDto[]>('GET', `${this.i18nUrl}/languages`);
  }

  /** Langue résolue côté serveur (cookie/query -> claim -> Accept-Language). */
  public detect(): Observable<DetectResponse> {
    return this.requestNoAuth<DetectResponse>('GET', `${this.i18nUrl}/detect`);
  }

  /** Persiste la préférence de langue sur le compte (authentifié). */
  public updateUserLanguage(language: string): Observable<UpdateLanguageResponse> {
    return this.request<UpdateLanguageResponse>('PATCH', `${this.baseUrl}/user/language`, { language });
  }
}
