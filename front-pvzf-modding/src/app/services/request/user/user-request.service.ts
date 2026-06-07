import { Injectable } from '@angular/core';
import { AbstractRequestService } from '../abstract-request.service';
import { Observable } from 'rxjs/internal/Observable';
import { PublicProfileModel, UserModel } from '../../../models/user/user.model';


@Injectable({
  providedIn: 'root'
})

export class UserRequestService extends AbstractRequestService {

  private url = this.baseUrl + '/user';

  public getUser(): Observable<UserModel> {
    return this.request<UserModel>('GET', this.url);
  }
  public getUserCardFragment(): Observable<number> {
    return this.request<number>('GET', this.url + '/cardFragment');
  }

  public getUserPdp(): Observable<Blob> {
    return this.request('GET', this.url + '/pdp', null, 'blob');
  }

  public patchUserPdp(file: File): Observable<void> {
    const formData = new FormData();
    formData.append('file', file);
    return this.request<void>('PATCH', this.url + '/pdp', formData);
  }

  public getAllUsers(): Observable<UserModel[]> {
    return this.request<UserModel[]>('GET', this.url);
  }

  public getUserByEmail(email: string): Observable<UserModel> {
    return this.request<UserModel>('GET', `${this.url}/${email}`);
  }

  public isVerified(): Observable<boolean> {
    return this.request<boolean>('GET', this.url + '/isVerified');
  }

  public patchUserPassword(password: string): Observable<UserModel> {
    return this.request<UserModel>('PATCH', this.url, { "password" : password });
  }

  public patchUserEmail(email: string): Observable<UserModel> {
    return this.request<UserModel>('PATCH', this.url, { "email" : email });
  }

  public patchUserName(username: string): Observable<UserModel> {
    return this.request<UserModel>('PATCH', this.url, { "username" : username });
  }

  public patchUserSlug(slug: string): Observable<{ message: string; slug: string }> {
    return this.request<{ message: string; slug: string }>('PATCH', this.url + '/slug', { slug });
  }

  public patchUserVisibility(isPublic: boolean): Observable<{ message: string; isPublic: boolean }> {
    return this.request<{ message: string; isPublic: boolean }>('PATCH', this.url + '/visibility', { isPublic });
  }

  public getPublicProfile(slug: string): Observable<PublicProfileModel> {
    return this.request<PublicProfileModel>('GET', `${this.url}/public/${encodeURIComponent(slug)}`);
  }

  public getPublicProfilePdp(slug: string): Observable<Blob> {
    return this.request('GET', `${this.url}/public/${encodeURIComponent(slug)}/pdp`, null, 'blob');
  }

  public deleteUser(): Observable<void> {
    return this.request<void>('DELETE', this.url);
  }

}
