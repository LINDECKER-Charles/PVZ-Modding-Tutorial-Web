import {Component, OnDestroy, OnInit, computed, inject, PLATFORM_ID} from '@angular/core';
import {CommonModule, isPlatformBrowser} from '@angular/common';
import {RouterModule} from '@angular/router';
import {FormsModule} from '@angular/forms';
import {Subject, Subscription} from 'rxjs';
import {debounceTime, distinctUntilChanged} from 'rxjs/operators';
import {finalize} from 'rxjs/operators';
import {TranslateModule, TranslateService} from '@ngx-translate/core';

import {UserModel} from '../../../../models/user/user.model';
import {AdminRequest} from '../../../../services/request/admin/admin-request';
import {RevealDirective} from '../../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';

type RoleFilter = 'ALL' | 'USER' | 'ADMIN' | 'SUPER_ADMIN' | 'BANNED';
type VerificationFilter = 'ALL' | 'VERIFIED' | 'UNVERIFIED';

@Component({
  selector: 'app-admin-users',
  imports: [CommonModule, RouterModule, FormsModule, TranslateModule, RevealDirective,  LocLinkPipe],
  templateUrl: './admin-users.html',
  styleUrl: './admin-users.css',
})
export class AdminUsers implements OnInit, OnDestroy {
  public users: UserModel[] = [];

  public readonly pageSizeOptions = [10, 20, 50, 100] as const;
  public pageSize: number = 20;
  public page = 1;
  public total = 0;

  public loading = true;
  public error: string | null = null;

  public search = '';
  public roleFilter: RoleFilter = 'ALL';
  public verificationFilter: VerificationFilter = 'ALL';

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly translate = inject(TranslateService);

  private readonly searchInput$ = new Subject<string>();
  private searchSub?: Subscription;

  public get totalPages(): number {
    return Math.max(1, Math.ceil(this.total / this.pageSize));
  }

  public get rangeFrom(): number {
    return this.total === 0 ? 0 : (this.page - 1) * this.pageSize + 1;
  }

  public get rangeTo(): number {
    return Math.min(this.page * this.pageSize, this.total);
  }

  public get pageNumbers(): number[] {
    const total = this.totalPages;
    const current = this.page;
    const span = 2;
    const start = Math.max(1, current - span);
    const end = Math.min(total, current + span);
    const pages: number[] = [];
    for (let p = start; p <= end; p++) pages.push(p);
    return pages;
  }

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;

    this.searchSub = this.searchInput$
      .pipe(debounceTime(300), distinctUntilChanged())
      .subscribe(() => this.reload(1));

    this.reload(1);
  }

  public ngOnDestroy(): void {
    this.searchSub?.unsubscribe();
  }

  public onSearchChange(): void {
    this.searchInput$.next(this.search);
  }

  public onFilterChange(): void {
    this.reload(1);
  }

  public onPageSizeChange(): void {
    this.reload(1);
  }

  public goToPage(target: number): void {
    const bounded = Math.min(Math.max(1, target), this.totalPages);
    if (bounded === this.page) return;
    this.reload(bounded);
  }

  public previous(): void { this.goToPage(this.page - 1); }
  public next(): void { this.goToPage(this.page + 1); }
  public first(): void { this.goToPage(1); }
  public last(): void { this.goToPage(this.totalPages); }

  private reload(page: number): void {
    this.loading = true;
    this.error = null;
    this.page = page;

    const filters = {
      search: this.search,
      role: this.roleFilter === 'ALL' ? undefined : this.roleFilter,
      verified: this.verificationFilter === 'ALL'
        ? undefined
        : this.verificationFilter === 'VERIFIED',
    };

    this.adminRequest
      .getUsers(this.pageSize, (page - 1) * this.pageSize, filters)
      .pipe(finalize(() => this.loading = false))
      .subscribe({
        next: (res) => {
          this.users = res.items;
          this.total = res.total;

          // Si la page demandée est vide (ex. suppression), on recule d'une
          // page pour éviter une vue vide alors que des résultats existent.
          if (this.users.length === 0 && this.page > 1 && this.total > 0) {
            this.reload(this.totalPages);
          }
        },
        error: () => {
          this.error = this.translate.instant('admin.users.loadError');
        },
      });
  }
}
