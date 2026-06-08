import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { ServiceResult } from '../../../models/user/friend.model';
import { ToggleReactionRequest } from '../../../models/forum/forum.model';

@Injectable({
  providedIn: 'root',
})
export class ReactionService extends AbstractRequestService {

  private readonly reactionUrl = `${this.baseUrl}/reactions`;

  public toggle(req: ToggleReactionRequest): Observable<ServiceResult> {
    return this.request<ServiceResult>('POST', this.reactionUrl, req);
  }
}
