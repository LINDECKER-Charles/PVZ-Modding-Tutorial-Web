import {Component, OnInit, inject} from '@angular/core';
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
})
export class AdminDashboard implements OnInit {
  public loading = true;
  public users: UserModel[] = [];

  private readonly adminRequest = inject(AdminRequest);

  public ngOnInit(): void {
    this.adminRequest.getUsers(80, 0).subscribe({
      next: (res) => {
        this.users = res.items;
        this.loading = false;
      },
      error: () => this.loading = false,
    });
  }

  public get bannedCount(): number {
    return this.users.filter((u) => u.role === 'BANNED').length;
  }

  public get adminCount(): number {
    return this.users.filter((u) => u.role === 'ADMIN' || u.role === 'SUPER_ADMIN').length;
  }

  public get verifiedCount(): number {
    return this.users.filter((u) => u.isVerified).length;
  }

  public get verificationRate(): number {
    return this.users.length ? Math.round((this.verifiedCount / this.users.length) * 100) : 0;
  }

  public get banRate(): number {
    return this.users.length ? Math.round((this.bannedCount / this.users.length) * 100) : 0;
  }

  public get newestUsers(): UserModel[] {
    return this.users.slice(0, 6);
  }
}
