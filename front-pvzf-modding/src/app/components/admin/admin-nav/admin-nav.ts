import {Component, inject} from '@angular/core';
import {CommonModule} from '@angular/common';
import {Router} from '@angular/router';
import {TranslateModule} from '@ngx-translate/core';
import { siteConfig } from '../../../site.config';

@Component({
  selector: 'app-admin-nav',
  imports: [CommonModule, TranslateModule],
  templateUrl: './admin-nav.html',
  styleUrl: './admin-nav.css',
})
export class AdminNav {
  public isOpen = false;
  protected readonly appName = siteConfig.name;

  private readonly router = inject(Router);

  public toggleMenu(): void {
    this.isOpen = !this.isOpen;
  }

  public closeMenu(): void {
    this.isOpen = false;
  }

  public navigateTo(path: string): void {
    this.router.navigate([path]);
    this.closeMenu();
  }

  public isActive(path: string): boolean {
    const url = this.router.url;
    if (path === '/admin/users') {
      return url === '/admin/users'
        || url.startsWith('/admin/users/')
        || url.startsWith('/admin/user/');
    }
    return url === path || url.startsWith(path + '/');
  }
}
