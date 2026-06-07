import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { RevealDirective } from '../../../../directives/reveal.directive';

@Component({
  selector: 'app-toggle-visibility',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective],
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

  public ngOnInit(): void {
    this.userService.getUser().subscribe({
      next: (user) => {
        this.isPublic = user.isPublic;
        this.slug = user.slug;
        this.isInitialLoading = false;
      },
      error: () => {
        this.error = "Impossible de charger les paramètres de visibilité.";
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
          ? "Votre profil est désormais public."
          : "Votre profil est désormais privé.";
        this.isLoading = false;
      },
      error: (err) => {
        this.error = err?.error?.message ?? "Impossible de mettre à jour la visibilité.";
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
