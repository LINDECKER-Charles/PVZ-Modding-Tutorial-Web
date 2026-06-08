import { Injectable } from '@angular/core';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { Observable } from 'rxjs';

@Injectable({
  providedIn: 'root'
})
export class SecurityRequestService extends AbstractRequestService {

  public sendVerificationEmail(): Observable<{ message: string }> {
    return this.httpPost<{ message: string }>(API.user.sendVerify);
  }

  public sendPasswordResetEmail(email: string): Observable<{ message: string }> {
    // `[FromQuery] email` (POST sans body) : `httpPostNoAuth` ne prend pas de params.
    // `encodeURIComponent` conservé pour encoder `+` dans les emails (que `HttpParams` laisse passer).
    return this.httpPostNoAuth<{ message: string }>(
      `${API.security.sendResetPassword}?email=${encodeURIComponent(email)}`,
      {},
    );
  }

  public changePassword(token: string, newPassword: string): Observable<{ message: string }> {
    return this.httpPostNoAuth<{ message: string }>(API.security.resetPassword, { token, newPassword });
  }

  public verifyEmail(token: string): Observable<{ message: string }> {
    // `[FromQuery] token` (POST sans body).
    return this.httpPostNoAuth<{ message: string }>(
      `${API.user.verify}?token=${encodeURIComponent(token)}`,
      {},
    );
  }

  public getEmailAvailability(email: string): Observable<boolean> {
    // `[FromQuery] email` (POST authentifié sans body).
    return this.httpPost<boolean>(
      `${API.security.emailAvailability}?email=${encodeURIComponent(email)}`,
      {},
    );
  }
}
