import { CommonModule } from '@angular/common';
import {Component, inject} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { PasswordRequirement, ValidationService } from '../../../../services/utils/validation.service';
import { RevealDirective } from '../../../../directives/reveal.directive';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-edit-password',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective, PasswordInputComponent, TranslateModule,  LocLinkPipe],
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
  private readonly translate: TranslateService = inject(TranslateService);

  public isLoading: boolean = false;

  public get passwordRequirements(): PasswordRequirement[] {
    const raw = this.validate.passwordRequirements(this.password);
    return raw.map(r => ({ ...r, label: this.translate.instant(`profile.editPassword.req.${r.key}`) }));
  }

  public get isPasswordValid(): boolean {
    return this.validate.validPassword(this.password);
  }

  public get passwordsMatch(): boolean {
    return this.password === this.confirmPassword;
  }

  public onSubmit(): void {
    if(!this.validate.validPassword(this.password)){
      this.error = this.translate.instant('profile.editPassword.errorWeak');
      return;
    }else if(this.password != this.confirmPassword){
      this.error = this.translate.instant('profile.editPassword.errorMismatch');
      return;
    }
    this.loading();
    this.userRequest.patchUserPassword(this.password).subscribe({
      next: () => {
        this.success = this.translate.instant('profile.editPassword.success');
        this.isLoading = false;
        this.password = "";
        this.confirmPassword = "";
      },
      error: () => {
        this.error = this.translate.instant('profile.editPassword.error');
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
