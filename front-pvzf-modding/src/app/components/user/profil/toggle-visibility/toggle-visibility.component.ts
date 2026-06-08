import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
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
  styleUrl: './toggle-visibility.component.css'
})
export class ToggleVisibilityComponent implements OnInit {

  public error: string | null = null;
  public success: string | null = null;
  public isPublic: boolean = false;
  public slug: string = '';
  public isLoading: boolean = false;
  public isInitialLoading: boolean = true;

  private userService = inject(UserRequestService);
  private readonly translate = inject(TranslateService);

  public ngOnInit(): void {
    this.userService.getUser().subscribe({
      next: (user) => {
        this.isPublic = user.isPublic;
        this.slug = user.slug;
        this.isInitialLoading = false;
      },
      error: () => {
        this.error = this.translate.instant('profile.visibility.errorLoad');
        this.isInitialLoading = false;
      }
    });
  }

  public toggle(): void {
    this.startLoading();
    const next = !this.isPublic;

    this.userService.patchUserVisibility(next).subscribe({
      next: (response) => {
        this.isPublic = response.isPublic;
        this.success = response.isPublic
          ? this.translate.instant('profile.visibility.successPublic')
          : this.translate.instant('profile.visibility.successPrivate');
        this.isLoading = false;
      },
      error: (err) => {
        this.error = err?.error?.message ?? this.translate.instant('profile.visibility.errorUpdate');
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
