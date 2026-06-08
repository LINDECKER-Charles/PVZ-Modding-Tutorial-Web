import {ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {CommonModule} from '@angular/common';
import {RouterModule} from '@angular/router';
import {TranslateModule} from '@ngx-translate/core';
import {AdminRequest} from '../../../services/request/admin/admin-request';
import {UserModel} from '../../../models/user/user.model';
import {AdminKpiCard} from './components/admin-kpi-card/admin-kpi-card';
import {AdminPanel} from './components/admin-panel/admin-panel';
import {RevealDirective} from '../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-admin-dashboard',
  imports: [CommonModule, RouterModule, TranslateModule, AdminKpiCard, AdminPanel, RevealDirective,  LocLinkPipe],
  templateUrl: './admin-dashboard.html',
  styleUrl: './admin-dashboard.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminDashboard implements OnInit {
  public readonly loading = signal(true);
  public readonly users = signal<UserModel[]>([]);

  private readonly adminRequest = inject(AdminRequest);
  private readonly destroyRef = inject(DestroyRef);

  public readonly bannedCount = computed(() =>
    this.users().filter((u) => u.role === 'BANNED').length
  );

  public readonly adminCount = computed(() =>
    this.users().filter((u) => u.role === 'ADMIN' || u.role === 'SUPER_ADMIN').length
  );

  public readonly verifiedCount = computed(() =>
    this.users().filter((u) => u.isVerified).length
  );

  public readonly verificationRate = computed(() =>
    this.users().length ? Math.round((this.verifiedCount() / this.users().length) * 100) : 0
  );

  public readonly banRate = computed(() =>
    this.users().length ? Math.round((this.bannedCount() / this.users().length) * 100) : 0
  );

  public readonly newestUsers = computed(() => this.users().slice(0, 6));

  public ngOnInit(): void {
    this.adminRequest.getUsers(80, 0).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (res) => {
        this.users.set(res.items);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }
}
