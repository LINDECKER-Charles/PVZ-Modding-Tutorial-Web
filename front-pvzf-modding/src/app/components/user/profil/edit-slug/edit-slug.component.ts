import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { catchError, EMPTY } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { ValidationService } from '../../../../services/utils/validation.service';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';
import { FormActionComponent } from '../../../shared/form-action/form-action.component';
import { FormState } from '../../../../services/forms/form-state';

@Component({
  selector: 'app-edit-slug',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, TranslateModule, LocLinkPipe, FormActionComponent],
  templateUrl: './edit-slug.component.html',
  styleUrl: './edit-slug.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class EditSlugComponent implements OnInit {
  public newSlug = '';
  public readonly currentSlug = signal('');
  public readonly nextAllowedAt = signal<Date | null>(null);
  public readonly isAdmin = signal(false);

  protected readonly state = inject(FormState);
  private readonly userService = inject(UserRequestService);
  private readonly validation = inject(ValidationService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public ngOnInit(): void {
    this.userService
      .getUser()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (user) => {
          this.currentSlug.set(user.slug);
          this.newSlug = user.slug;
          const role = user.role?.toUpperCase();
          this.isAdmin.set(role === 'ADMIN' || role === 'SUPER_ADMIN');
          if (!this.isAdmin() && user.slugChangedAt) {
            const next = new Date(user.slugChangedAt);
            next.setUTCHours(next.getUTCHours() + 24);
            if (next > new Date()) {
              this.nextAllowedAt.set(next);
            }
          }
        },
      });
  }

  public onSlugInput(value: string): void {
    this.newSlug = value.trim().toLowerCase();
  }

  public updateSlug(): void {
    const normalized = this.newSlug.trim().toLowerCase();

    if (!this.validation.validSlug(normalized)) {
      this.state.reset();
      this.state.error.set(this.translate.instant('profile.editSlug.errorInvalidSlug'));
      return;
    }

    if (normalized === this.currentSlug()) {
      this.state.reset();
      this.state.error.set(this.translate.instant('profile.editSlug.errorSameSlug'));
      return;
    }

    this.state
      .run(this.userService.patchUserSlug(normalized), {
        successMessage: this.translate.instant('profile.editSlug.successUpdated'),
        mapError: (err) =>
          (err as { error?: { message?: string } })?.error?.message ??
          this.translate.instant('profile.editSlug.errorUpdateFailed'),
        onSuccess: (response) => {
          this.currentSlug.set(response.slug);
          this.newSlug = response.slug;
          if (!this.isAdmin()) {
            this.nextAllowedAt.set(new Date(Date.now() + 24 * 60 * 60 * 1000));
          }
        },
      })
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }
}
