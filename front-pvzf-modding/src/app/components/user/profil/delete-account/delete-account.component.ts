import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { catchError, EMPTY, switchMap, throwError } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { AuthService } from '../../../../services/request/auth.service';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { RevealDirective } from '../../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';
import { FormState } from '../../../../services/forms/form-state';

/** Identifie l'étape ayant échoué pour produire le bon message d'erreur. */
type DeletionStage = 'auth' | 'deletion';

@Component({
  selector: 'app-delete-account',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, PasswordInputComponent, RevealDirective, TranslateModule, LocLinkPipe],
  templateUrl: './delete-account.component.html',
  styleUrl: './delete-account.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class DeleteAccountComponent {
  public confirmationText = '';
  public password = '';
  public email = '';

  public readonly showPasswordModal = signal(false);

  protected readonly state = inject(FormState);
  private readonly userRequest = inject(UserRequestService);
  private readonly auth = inject(AuthService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public openPasswordModal(): void {
    this.showPasswordModal.set(true);
  }

  public closePasswordModal(): void {
    this.showPasswordModal.set(false);
    this.password = '';
    this.state.error.set(null);
  }

  public confirmDeletion(): void {
    this.state
      .run(
        this.auth.login(this.email, this.password).pipe(
          catchError((err) => throwError(() => this.staged(err, 'auth'))),
          switchMap(() =>
            this.userRequest.deleteUser().pipe(
              catchError((err) => throwError(() => this.staged(err, 'deletion'))),
            ),
          ),
        ),
        {
          onSuccess: () => this.auth.logout(),
          mapError: (err) =>
            (err as { stage?: DeletionStage }).stage === 'deletion'
              ? this.translate.instant('profile.deleteAccount.errorDeletion')
              : this.translate.instant('profile.deleteAccount.errorAccessDenied'),
        },
      )
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }

  /** Annote l'erreur avec l'étape pour la résolution du message dans `mapError`. */
  private staged(err: unknown, stage: DeletionStage): unknown {
    if (err && typeof err === 'object') {
      (err as { stage?: DeletionStage }).stage = stage;
      return err;
    }
    return { cause: err, stage };
  }
}
