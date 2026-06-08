import { CommonModule, isPlatformBrowser } from '@angular/common';
import { Component, inject, OnInit, PLATFORM_ID } from '@angular/core';
import { ReactiveFormsModule, FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { UserModel } from '../../../models/user/user.model';
import { AdminRequest } from '../../../services/request/admin/admin-request';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';


@Component({
  selector: 'app-all-users',
  standalone: true,
  imports: [CommonModule, RouterModule, ReactiveFormsModule, FormsModule, TranslateModule,  LocLinkPipe],
  templateUrl: './all-users.component.html',
  styleUrl: './all-users.component.css'
})
export class AllUsersComponent implements OnInit {

  public users: UserModel[] = [];

  public loading: boolean = false;
  public error: string | null = null;

  private platformId = inject(PLATFORM_ID);
  private readonly adminRequest: AdminRequest = inject(AdminRequest);

  ngOnInit(): void {
    if(isPlatformBrowser(this.platformId)){
      this.adminRequest.getUsers().subscribe({
        next: (res) => {
          this.users = res.items;
        },
        error: (err) => {
          this.error = err;
        },
        complete: () => {
          this.loading = false;
        }
      })
    }
  }
}
