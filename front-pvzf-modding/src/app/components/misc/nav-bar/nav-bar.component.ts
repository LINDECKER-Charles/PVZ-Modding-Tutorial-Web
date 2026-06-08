import { Component, effect, inject, PLATFORM_ID } from '@angular/core';
import { CommonModule, DOCUMENT, isPlatformBrowser } from '@angular/common';
import { NavigationEnd, Router, RouterModule } from '@angular/router';
import { filter } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { signal } from '@angular/core';

import { TranslateModule } from '@ngx-translate/core';

import { AuthService } from '../../../services/request/auth.service';
import { Theme } from '../../../services/core/theme';
import { siteConfig } from '../../../site.config';
import { NavMenuComponent } from '../nav-menu/nav-menu.component';
import { LanguageSwitcherComponent } from '../language-switcher/language-switcher.component';

@Component({
  selector: 'app-nav-bar',
  standalone: true,
  imports: [CommonModule, RouterModule, NavMenuComponent, LanguageSwitcherComponent, TranslateModule],
  templateUrl: './nav-bar.component.html',
  styleUrl: './nav-bar.component.css',
})
export class NavBarComponent {
  public readonly drawerOpen = signal(false);

  protected readonly appName = siteConfig.name;
  public readonly theme = inject(Theme);
  public readonly auth = inject(AuthService);

  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);

  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.drawerOpen.set(false));

    effect(() => {
      if (!isPlatformBrowser(this.platformId)) return;
      const body = this.document.body;
      if (!body) return;
      body.classList.toggle('nav-drawer-locked', this.drawerOpen());
    });
  }

  public toggleDrawer(): void {
    this.drawerOpen.update((v) => !v);
  }

  public closeDrawer(): void {
    this.drawerOpen.set(false);
  }

  public logout(): void {
    this.auth.logout();
    this.closeDrawer();
  }
}
