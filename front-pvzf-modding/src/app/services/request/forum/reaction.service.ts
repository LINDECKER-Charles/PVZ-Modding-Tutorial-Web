import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { ServiceResult } from '../../../models/user/friend.model';
import { ToggleReactionRequest } from '../../../models/forum/forum.model';

@Injectable({
  providedIn: 'root',
})
export class ReactionService extends AbstractRequestService {

  public toggle(req: ToggleReactionRequest): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.reactions.base, req);
  }
}
