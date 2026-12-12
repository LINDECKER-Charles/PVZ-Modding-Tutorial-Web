import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { BackupRunState, BackupStatus } from '../../../models/admin/backups.model';

/** Onglet Sauvegardes (`/api/admin/backups`, SUPER_ADMIN). */
@Injectable({
  providedIn: 'root',
})
export class BackupRequest extends AbstractRequestService {
  public getStatus(): Observable<BackupStatus> {
    return this.httpGet<BackupStatus>(API.adminBackups.status);
  }

  /** Lance un instantané (base + médias) en arrière-plan ; 409 si déjà en cours ou non configuré. */
  public runSnapshot(): Observable<BackupRunState> {
    return this.httpPost<BackupRunState>(API.adminBackups.run);
  }
}
