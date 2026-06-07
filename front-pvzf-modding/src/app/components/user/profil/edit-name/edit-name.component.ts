import { CommonModule } from '@angular/common';
import {Component, inject} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { RevealDirective } from '../../../../directives/reveal.directive';

@Component({
  selector: 'app-edit-name',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective],
  templateUrl: './edit-name.component.html',
  styleUrl: './edit-name.component.css'
})
export class EditNameComponent {

  public error: string | null = null;
  public success: string | null = null;
  public newName: string = '';
  public isLoading: boolean = false;

  private userService: UserRequestService = inject(UserRequestService);

  public updateName(): void {
    this.loading();
    this.userService.patchUserName(this.newName).subscribe({
      next: (response) => {
        console.log(response);
        this.success = "Nom mis à jour avec succès.";
        this.error = null;
        this.isLoading = false;
      },
      error: () => {
        this.error = "Impossible de changer votre nom, ressayer plus tard";
        this.success = null;
        this.isLoading = false;
      }
    })
  }

  private loading(): void {
    this.isLoading = true;
    this.success = null;
    this.error = null;
  }
}
