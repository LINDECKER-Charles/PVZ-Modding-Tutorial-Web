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

  // E-mails et jetons voyagent dans le corps, jamais dans l'URL (journaux, Referer).
  public sendPasswordResetEmail(email: string): Observable<{ message: string }> {
    return this.httpPostNoAuth<{ message: string }>(API.security.sendResetPassword, { email });
  }

  public changePassword(token: string, newPassword: string): Observable<{ message: string }> {
    return this.httpPostNoAuth<{ message: string }>(API.security.resetPassword, { token, newPassword });
  }

  public verifyEmail(token: string): Observable<{ message: string }> {
    return this.httpPostNoAuth<{ message: string }>(API.user.verify, { token });
  }

  public getEmailAvailability(email: string): Observable<boolean> {
    return this.httpPost<boolean>(API.security.emailAvailability, { email });
  }
}
