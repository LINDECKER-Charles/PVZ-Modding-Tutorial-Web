import { CommonModule } from '@angular/common';
import {ChangeDetectorRef, Component, inject} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { AuthService } from '../../../../services/request/auth.service';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { ValidationService } from '../../../../services/utils/validation.service';
import { UserModel } from '../../../../models/user/user.model';
import { SecurityRequestService } from '../../../../services/request/user/security-request.service';
import { RevealDirective } from '../../../../directives/reveal.directive';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-edit-email',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective, TranslateModule,  LocLinkPipe],
  templateUrl: './edit-email.component.html',
  styleUrl: './edit-email.component.css'
})
export class EditEmailComponent {

  public newEmail: string = '';
  public user : UserModel | null = null;

  private checkTimeout: any = null;
  public checking: boolean = true;
  public emailTaken: boolean = false;

  public submitted: boolean = false;
  public error: string | null = null;
  public success: string | null = null;
  public isLoading: boolean = false;

  private cd: ChangeDetectorRef = inject(ChangeDetectorRef);
  private userRequest: UserRequestService = inject(UserRequestService);
  private auth: AuthService = inject(AuthService);
  private validate: ValidationService = inject(ValidationService);
  private securityRequest: SecurityRequestService = inject(SecurityRequestService);
  private readonly translate: TranslateService = inject(TranslateService);

  public checkEmailAvailability(): void {
    this.checking = true;
    this.success = null;
    this.submitted = false;
    if (this.checkTimeout) {
      clearTimeout(this.checkTimeout);
    }

    this.checkTimeout = setTimeout(() => {
      if(!this.validate.validEmail(this.newEmail)){
        this.error = this.translate.instant('profile.editEmail.invalidEmail');
        this.checking = false;
        return;
      }
      this.securityRequest.getEmailAvailability(this.newEmail).subscribe({
        next: (response) => {
          response ? this.emailTaken = true : this.emailTaken = false;
          this.checking = false;
        },
        error: (err) => {
          console.log(err);
          this.error = this.translate.instant('profile.editEmail.checkError');
          this.checking = false;
        }
      });
    }, 500);
  }

  public submit(): void {
    this.loading();

    this.userRequest.patchUserEmail(this.newEmail).subscribe({
      next: () => {
        this.auth.refresh().subscribe({
          next: () => {
            console.log('dernier step : ' + this.isLoading);
            this.success = this.translate.instant('profile.editEmail.success');
            this.isLoading = false;
            console.log('dernier step : ' + this.isLoading);
          },
          error: (err) => {
            console.log(err);
            this.error = this.translate.instant('profile.editEmail.error');
            this.isLoading = false;
          },
          complete: () => {
            this.cd.markForCheck();
          }
        });
      },
      error: (error) => {
        console.log(error);
        this.error = this.translate.instant('profile.editEmail.error');
        this.isLoading = false;
      }
    });
  }

  private loading(): void {
    this.isLoading = true;
    this.success = null;
    this.submitted = true;
    this.error = null;
  }
}
