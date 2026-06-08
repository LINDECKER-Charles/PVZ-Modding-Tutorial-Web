import { CommonModule } from '@angular/common';
import {Component, inject} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { RevealDirective } from '../../../../directives/reveal.directive';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-edit-name',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective, TranslateModule,  LocLinkPipe],
  templateUrl: './edit-name.component.html',
  styleUrl: './edit-name.component.css'
})
export class EditNameComponent {

  public error: string | null = null;
  public success: string | null = null;
  public newName: string = '';
  public isLoading: boolean = false;

  private userService: UserRequestService = inject(UserRequestService);
  private readonly translate: TranslateService = inject(TranslateService);

  public updateName(): void {
    this.loading();
    this.userService.patchUserName(this.newName).subscribe({
      next: (response) => {
        console.log(response);
        this.success = this.translate.instant('profile.editName.success');
        this.error = null;
        this.isLoading = false;
      },
      error: () => {
        this.error = this.translate.instant('profile.editName.error');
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
