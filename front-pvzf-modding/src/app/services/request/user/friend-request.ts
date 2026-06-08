import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {AbstractRequestService} from '../abstract-request.service';
import { API } from '../api-endpoints';
import {FriendRequestDto, ServiceResult, UserPreview} from '../../../models/user/friend.model';

@Injectable({
  providedIn: 'root',
})
export class FriendRequestService extends AbstractRequestService {

  public sendRequest(slug: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.friend.request, { slug });
  }

  public acceptRequest(slug: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.friend.accept, { slug });
  }

  public rejectRequest(slug: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.friend.reject, { slug });
  }

  public cancelRequest(slug: string): Observable<ServiceResult> {
    // DELETE avec corps (`[FromBody]` côté API) : non couvert par `httpDelete`.
    return this.request<ServiceResult>('DELETE', `${this.baseUrl}${API.friend.request}`, { slug });
  }

  public removeFriend(slug: string): Observable<ServiceResult> {
    // DELETE avec corps (`[FromBody]` côté API) : non couvert par `httpDelete`.
    return this.request<ServiceResult>('DELETE', `${this.baseUrl}${API.friend.friend}`, { slug });
  }

  public getFriends(): Observable<UserPreview[]> {
    return this.httpGet<UserPreview[]>(API.friend.list);
  }

  public getReceivedRequests(): Observable<FriendRequestDto[]> {
    return this.httpGet<FriendRequestDto[]>(API.friend.requestsReceived);
  }

  public getSentRequests(): Observable<FriendRequestDto[]> {
    return this.httpGet<FriendRequestDto[]>(API.friend.requestsSent);
  }
}
