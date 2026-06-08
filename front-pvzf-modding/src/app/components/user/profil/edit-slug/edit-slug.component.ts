import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { RevealDirective } from '../../../../directives/reveal.directive';
import { ValidationService } from '../../../../services/utils/validation.service';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-edit-slug',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective, TranslateModule,  LocLinkPipe],
  templateUrl: './edit-slug.component.html',
  styleUrl: './edit-slug.component.css'
})
export class EditSlugComponent implements OnInit {

  public error: string | null = null;
  public success: string | null = null;
  public newSlug: string = '';
  public currentSlug: string = '';
  public isLoading: boolean = false;
  public nextAllowedAt: Date | null = null;
  public isAdmin: boolean = false;

  private userService = inject(UserRequestService);
  private validation = inject(ValidationService);
  private readonly translate = inject(TranslateService);

  public ngOnInit(): void {
    this.userService.getUser().subscribe({
      next: (user) => {
        this.currentSlug = user.slug;
        this.newSlug = user.slug;
        const role = user.role?.toUpperCase();
        this.isAdmin = role === 'ADMIN' || role === 'SUPER_ADMIN';
        if (!this.isAdmin && user.slugChangedAt) {
          const next = new Date(user.slugChangedAt);
          next.setUTCHours(next.getUTCHours() + 24);
          if (next > new Date()) {
            this.nextAllowedAt = next;
          }
        }
      }
    });
  }

  public onSlugInput(value: string): void {
    this.newSlug = value.trim().toLowerCase();
  }

  public updateSlug(): void {
    this.startLoading();

    const normalized = this.newSlug.trim().toLowerCase();

    if (!this.validation.validSlug(normalized)) {
      this.error = this.translate.instant('profile.editSlug.errorInvalidSlug');
      this.isLoading = false;
      return;
    }

    if (normalized === this.currentSlug) {
      this.error = this.translate.instant('profile.editSlug.errorSameSlug');
      this.isLoading = false;
      return;
    }

    this.userService.patchUserSlug(normalized).subscribe({
      next: (response) => {
        this.success = this.translate.instant('profile.editSlug.successUpdated');
        this.error = null;
        this.currentSlug = response.slug;
        this.newSlug = response.slug;
        if (!this.isAdmin) {
          this.nextAllowedAt = new Date(Date.now() + 24 * 60 * 60 * 1000);
        }
        this.isLoading = false;
      },
      error: (err) => {
        this.error = err?.error?.message ?? this.translate.instant('profile.editSlug.errorUpdateFailed');
        this.success = null;
        this.isLoading = false;
      }
    });
  }

  private startLoading(): void {
    this.isLoading = true;
    this.success = null;
    this.error = null;
  }
}
