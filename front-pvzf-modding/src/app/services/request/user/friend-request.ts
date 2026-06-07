import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {AbstractRequestService} from '../abstract-request.service';
import {FriendRequestDto, ServiceResult, UserPreview} from '../../../models/user/friend.model';

@Injectable({
  providedIn: 'root',
})
export class FriendRequestService extends AbstractRequestService {

  private readonly friendUrl = `${this.baseUrl}/friend`;

  public sendRequest(slug: string): Observable<ServiceResult> {
    return this.request<ServiceResult>(
      'POST',
      `${this.friendUrl}/request`,
      { slug }
    );
  }

  public acceptRequest(slug: string): Observable<ServiceResult> {
    return this.request<ServiceResult>(
      'POST',
      `${this.friendUrl}/accept`,
      { slug }
    );
  }

  public rejectRequest(slug: string): Observable<ServiceResult> {
    return this.request<ServiceResult>(
      'POST',
      `${this.friendUrl}/reject`,
      { slug }
    );
  }

  public cancelRequest(slug: string): Observable<ServiceResult> {
    return this.request<ServiceResult>(
      'DELETE',
      `${this.friendUrl}/request`,
      { slug }
    );
  }

  public removeFriend(slug: string): Observable<ServiceResult> {
    return this.request<ServiceResult>(
      'DELETE',
      `${this.friendUrl}/friend`,
      { slug }
    );
  }

  public getFriends(): Observable<UserPreview[]> {
    return this.request<UserPreview[]>(
      'GET',
      `${this.friendUrl}/list`
    );
  }

  public getReceivedRequests(): Observable<FriendRequestDto[]> {
    return this.request<FriendRequestDto[]>(
      'GET',
      `${this.friendUrl}/requests/received`
    );
  }

  public getSentRequests(): Observable<FriendRequestDto[]> {
    return this.request<FriendRequestDto[]>(
      'GET',
      `${this.friendUrl}/requests/sent`
    );
  }
}
