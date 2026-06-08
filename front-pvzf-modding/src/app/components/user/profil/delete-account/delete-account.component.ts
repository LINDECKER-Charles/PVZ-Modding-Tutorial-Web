import { CommonModule } from '@angular/common';
import {ChangeDetectorRef, Component, inject} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { AuthService } from '../../../../services/request/auth.service';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { RevealDirective } from '../../../../directives/reveal.directive';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-delete-account',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective, PasswordInputComponent, TranslateModule,  LocLinkPipe],
  templateUrl: './delete-account.component.html',
  styleUrl: './delete-account.component.css'
})
export class DeleteAccountComponent {

  public confirmationText: string = '';
  public password: string = '';
  public email: string = '';

  public error: string | null = null;
  public showPasswordModal: boolean = false;
  public isLoading: boolean = false;

  private cd: ChangeDetectorRef = inject(ChangeDetectorRef);
  private userRequest: UserRequestService = inject(UserRequestService);
  private auth: AuthService = inject(AuthService);
  private readonly translate = inject(TranslateService);

  public openPasswordModal() {
    this.showPasswordModal = true;
  }

  public closePasswordModal() {
    this.showPasswordModal = false;
    this.password = '';
    this.error = null;
  }

  public confirmDeletion() {
    console.log('confirmDeletion');
    this.auth.login(this.email, this.password).subscribe({
      next: () => {
        this.userRequest.deleteUser().subscribe({
          next: (result) => {
            console.log(result);
            this.auth.logout();
          },
          error: () => {
            this.error = this.translate.instant('profile.deleteAccount.errorDeletion');
          },
          complete: () => {
            this.cd.markForCheck();
          }
        })
      },
      error: () => {
        this.error = this.translate.instant('profile.deleteAccount.errorAccessDenied');
      }
    })

  }
}
