import { CommonModule, isPlatformBrowser } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, PLATFORM_ID, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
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
  styleUrl: './all-users.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AllUsersComponent implements OnInit {

  public readonly users = signal<UserModel[]>([]);

  public readonly loading = signal<boolean>(false);
  public readonly error = signal<string | null>(null);

  private platformId = inject(PLATFORM_ID);
  private readonly adminRequest: AdminRequest = inject(AdminRequest);
  private readonly destroyRef = inject(DestroyRef);

  ngOnInit(): void {
    if(isPlatformBrowser(this.platformId)){
      this.adminRequest.getUsers().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: (res) => {
          this.users.set(res.items);
        },
        error: (err) => {
          this.error.set(err);
        },
        complete: () => {
          this.loading.set(false);
        }
      })
    }
  }
}
