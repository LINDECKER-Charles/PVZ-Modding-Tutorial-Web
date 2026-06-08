import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { catchError, EMPTY } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';
import { FormActionComponent } from '../../../shared/form-action/form-action.component';
import { FormState } from '../../../../services/forms/form-state';

@Component({
  selector: 'app-edit-name',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, TranslateModule, LocLinkPipe, FormActionComponent],
  templateUrl: './edit-name.component.html',
  styleUrl: './edit-name.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class EditNameComponent {
  public newName = '';

  protected readonly state = inject(FormState);
  private readonly userService = inject(UserRequestService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public updateName(): void {
    this.state
      .run(this.userService.patchUserName(this.newName), {
        successMessage: this.translate.instant('profile.editName.success'),
        errorMessage: this.translate.instant('profile.editName.error'),
      })
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }
}
