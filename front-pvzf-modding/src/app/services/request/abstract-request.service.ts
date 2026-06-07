import { HttpClient } from '@angular/common/http';
import { inject, Injectable, PLATFORM_ID } from '@angular/core';
import { AuthService } from './auth.service';
import { Router } from '@angular/router';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { isPlatformBrowser } from '@angular/common';

@Injectable({
  providedIn: 'root'
})
export abstract class AbstractRequestService {

  protected baseUrl = environment.apiUrl + "/api";

  protected http: HttpClient = inject(HttpClient);
  protected auth: AuthService = inject(AuthService);
  protected router: Router = inject(Router);
  private platformId = inject(PLATFORM_ID);

  protected request<T>(
    method: string,
    url: string,
    body?: any
  ): Observable<T>;

    protected request(
      method: string,
      url: string,
      body: any,
      responseType: 'blob'
    ): Observable<Blob>;

    protected request<T>(
      method: string,
      url: string,
      body?: any,
      responseType: 'json' | 'blob' = 'json'
    ): Observable<any> {

      return this.http.request(method, url, {
        body,
        responseType,
        withCredentials: true
      });
    }

    protected requestNoAuth<T>(
      method: string,
      url: string,
      body?: any
    ): Observable<T> {

      if (!isPlatformBrowser(this.platformId)) {
        return new Observable<T>();
      }

      return this.http.request<T>(method, url, {
        body,
        withCredentials: true
      });
    }
}
