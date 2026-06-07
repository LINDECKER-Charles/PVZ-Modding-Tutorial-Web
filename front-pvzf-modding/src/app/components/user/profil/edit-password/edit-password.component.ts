import { CommonModule } from '@angular/common';
import {Component, inject} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { PasswordRequirement, ValidationService } from '../../../../services/utils/validation.service';
import { RevealDirective } from '../../../../directives/reveal.directive';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';

@Component({
  selector: 'app-edit-password',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective, PasswordInputComponent],
  templateUrl: './edit-password.component.html',
  styleUrl: './edit-password.component.css'
})
export class EditPasswordComponent {

  public password: string = '';
  public confirmPassword: string = '';

  public error: string | null = null;
  public success: string | null = null;

  private userRequest: UserRequestService = inject(UserRequestService);
  private validate: ValidationService = inject(ValidationService);

  public isLoading: boolean = false;

  public get passwordRequirements(): PasswordRequirement[] {
    return this.validate.passwordRequirements(this.password);
  }

  public get isPasswordValid(): boolean {
    return this.validate.validPassword(this.password);
  }

  public get passwordsMatch(): boolean {
    return this.password === this.confirmPassword;
  }

  public onSubmit(): void {
    if(!this.validate.validPassword(this.password)){
      this.error = "Mot de passe trop faible.";
      return;
    }else if(this.password != this.confirmPassword){
      this.error = "Les mots de passe ne correspond pas";
      return;
    }
    this.loading();
    this.userRequest.patchUserPassword(this.password).subscribe({
      next: () => {
        this.success = "Changement du mot de passe réussi";
        this.isLoading = false;
        this.password = "";
        this.confirmPassword = "";
      },
      error: () => {
        this.error = "Une erreur c'est produite, réessayer plus tard!";
        this.isLoading = false;
      }
    });
  }

  private loading(): void {
    this.isLoading = true;
    this.success = null;
    this.error = null;
  }
}
