import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { RevealDirective } from '../../../../directives/reveal.directive';
import { CheckboxComponent } from '../../../shared/checkbox/checkbox.component';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-toggle-visibility',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, TranslateModule, CheckboxComponent,  LocLinkPipe],
  templateUrl: './toggle-visibility.component.html',
  styleUrl: './toggle-visibility.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToggleVisibilityComponent implements OnInit {

  public readonly error = signal<string | null>(null);
  public readonly success = signal<string | null>(null);
  public readonly isPublic = signal<boolean>(false);
  public readonly slug = signal<string>('');
  public readonly isLoading = signal<boolean>(false);
  public readonly isInitialLoading = signal<boolean>(true);

  private userService = inject(UserRequestService);
  private readonly translate = inject(TranslateService);
  private destroyRef = inject(DestroyRef);

  public ngOnInit(): void {
    this.userService.getUser()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (user) => {
          this.isPublic.set(user.isPublic);
          this.slug.set(user.slug);
          this.isInitialLoading.set(false);
        },
        error: () => {
          this.error.set(this.translate.instant('profile.visibility.errorLoad'));
          this.isInitialLoading.set(false);
        }
      });
  }

  public toggle(): void {
    this.startLoading();
    const next = !this.isPublic();

    this.userService.patchUserVisibility(next)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          this.isPublic.set(response.isPublic);
          this.success.set(response.isPublic
            ? this.translate.instant('profile.visibility.successPublic')
            : this.translate.instant('profile.visibility.successPrivate'));
          this.isLoading.set(false);
        },
        error: (err) => {
          this.error.set(err?.error?.message ?? this.translate.instant('profile.visibility.errorUpdate'));
          this.isLoading.set(false);
        }
      });
  }

  private startLoading(): void {
    this.isLoading.set(true);
    this.success.set(null);
    this.error.set(null);
  }
}
