import { Injectable } from '@angular/core';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { Observable } from 'rxjs/internal/Observable';
import { PublicProfileModel, UserModel } from '../../../models/user/user.model';


@Injectable({
  providedIn: 'root'
})

export class UserRequestService extends AbstractRequestService {

  public getUser(): Observable<UserModel> {
    return this.httpGet<UserModel>(API.user.base);
  }
  public getUserCardFragment(): Observable<number> {
    return this.httpGet<number>(API.user.cardFragment);
  }

  public getUserPdp(): Observable<Blob> {
    // Réponse `blob` : non couverte par les helpers typés `json`.
    return this.request('GET', `${this.baseUrl}${API.user.pdp}`, null, 'blob');
  }

  public patchUserPdp(file: File): Observable<void> {
    const formData = new FormData();
    formData.append('file', file);
    return this.httpPatch<void>(API.user.pdp, formData);
  }

  public getAllUsers(): Observable<UserModel[]> {
    return this.httpGet<UserModel[]>(API.user.base);
  }

  public getUserByEmail(email: string): Observable<UserModel> {
    return this.httpGet<UserModel>(API.user.byEmail(email));
  }

  public isVerified(): Observable<boolean> {
    return this.httpGet<boolean>(API.user.isVerified);
  }

  /** Le mot de passe actuel est exigé par l'API pour tout changement d'identifiants. */
  public patchUserPassword(password: string, currentPassword: string): Observable<UserModel> {
    return this.httpPatch<UserModel>(API.user.base, { password, currentPassword });
  }

  /** Le mot de passe actuel est exigé par l'API pour tout changement d'identifiants. */
  public patchUserEmail(email: string, currentPassword: string): Observable<UserModel> {
    return this.httpPatch<UserModel>(API.user.base, { email, currentPassword });
  }

  public patchUserName(username: string): Observable<UserModel> {
    return this.httpPatch<UserModel>(API.user.base, { "username" : username });
  }

  public patchUserSlug(slug: string): Observable<{ message: string; slug: string }> {
    return this.httpPatch<{ message: string; slug: string }>(API.user.slug, { slug });
  }

  public patchUserVisibility(isPublic: boolean): Observable<{ message: string; isPublic: boolean }> {
    return this.httpPatch<{ message: string; isPublic: boolean }>(API.user.visibility, { isPublic });
  }

  public getPublicProfile(slug: string): Observable<PublicProfileModel> {
    return this.httpGet<PublicProfileModel>(API.user.publicProfile(encodeURIComponent(slug)));
  }

  public getPublicProfilePdp(slug: string): Observable<Blob> {
    // Réponse `blob` : non couverte par les helpers typés `json`.
    return this.request('GET', `${this.baseUrl}${API.user.publicProfilePdp(encodeURIComponent(slug))}`, null, 'blob');
  }

  public deleteUser(): Observable<void> {
    return this.httpDelete<void>(API.user.base);
  }

}
