import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostListener,
  effect,
  inject,
  signal,
  viewChild,
  PLATFORM_ID,
} from '@angular/core';
import { CommonModule, DOCUMENT, isPlatformBrowser } from '@angular/common';
import { NavigationEnd, Router, RouterModule } from '@angular/router';
import { filter } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { TranslateModule } from '@ngx-translate/core';

import { AuthService } from '../../../services/request/auth.service';
import { Theme } from '../../../services/core/theme';
import { LanguageService } from '../../../services/core/language';
import { siteConfig } from '../../../site.config';
import { NavMenuComponent } from '../nav-menu/nav-menu.component';
import { LanguageSwitcherComponent } from '../language-switcher/language-switcher.component';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { NotificationBellComponent } from '../../user/notification-bell/notification-bell.component';
import { MessagingBellComponent } from '../../user/messaging-bell/messaging-bell.component';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';

@Component({
  selector: 'app-nav-bar',
  standalone: true,
  imports: [CommonModule, RouterModule, NavMenuComponent, LanguageSwitcherComponent, TranslateModule, LocLinkPipe, NotificationBellComponent, MessagingBellComponent, PvzfSpriteComponent],
  templateUrl: './nav-bar.component.html',
  styleUrl: './nav-bar.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NavBarComponent {
  public readonly drawerOpen = signal(false);

  protected readonly appName = siteConfig.name;
  public readonly theme = inject(Theme);
  public readonly auth = inject(AuthService);

  private readonly language = inject(LanguageService);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);

  /** The slide-in drawer; used to scope the focus trap when open. */
  private readonly drawerRef = viewChild<ElementRef<HTMLElement>>('drawer');

  /** Element focused before the drawer opened, restored on close. */
  private lastFocused: HTMLElement | null = null;

  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.closeDrawer());

    effect(() => {
      if (!isPlatformBrowser(this.platformId)) return;
      const body = this.document.body;
      if (!body) return;
      body.classList.toggle('nav-drawer-locked', this.drawerOpen());
    });
  }

  public toggleDrawer(): void {
    if (!this.drawerOpen() && isPlatformBrowser(this.platformId)) {
      this.lastFocused = this.document.activeElement as HTMLElement | null;
    }
    this.drawerOpen.update((v) => !v);
    if (this.drawerOpen() && isPlatformBrowser(this.platformId)) {
      // Defer past the change-detection flush (zoneless) so `inert` has been
      // removed from the drawer before we move focus into it.
      setTimeout(() => this.focusFirstInDrawer(), 0);
    }
  }

  public closeDrawer(): void {
    const wasOpen = this.drawerOpen();
    this.drawerOpen.set(false);
    if (wasOpen && isPlatformBrowser(this.platformId)) {
      this.lastFocused?.focus?.();
      this.lastFocused = null;
    }
  }

  /** Move focus to the first focusable control inside the open drawer. */
  private focusFirstInDrawer(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    const focusables = this.getDrawerFocusables();
    focusables[0]?.focus();
  }

  private getDrawerFocusables(): HTMLElement[] {
    const root = this.drawerRef()?.nativeElement;
    if (!root) return [];
    const selector =
      'a[href], button:not([disabled]), input:not([disabled]), [tabindex]:not([tabindex="-1"])';
    return Array.from(root.querySelectorAll<HTMLElement>(selector)).filter(
      (el) => el.offsetParent !== null || el === this.document.activeElement,
    );
  }

  /** Trap Tab within the open drawer and close on Escape. */
  @HostListener('document:keydown', ['$event'])
  public onKeydown(event: KeyboardEvent): void {
    if (!this.drawerOpen()) return;

    if (event.key === 'Escape') {
      event.preventDefault();
      this.closeDrawer();
      return;
    }

    if (event.key !== 'Tab') return;

    const focusables = this.getDrawerFocusables();
    if (focusables.length === 0) return;

    const first = focusables[0];
    const last = focusables[focusables.length - 1];
    const active = this.document.activeElement as HTMLElement | null;

    if (event.shiftKey && active === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && active === last) {
      event.preventDefault();
      first.focus();
    }
  }

  public logout(): void {
    this.auth.logout();
    this.closeDrawer();
  }

  /**
   * Navigate to the discovery page with the typed query.
   *
   * PP2-U1: the search fields were removed from the nav markup (desktop +
   * drawer). This handler and the /search route are intentionally kept so the
   * bar can be re-enabled later without rewiring the logic. Currently unused.
   */
  public submitSearch(event: Event, input: HTMLInputElement): void {
    event.preventDefault();
    const q = input.value.trim();
    this.closeDrawer();
    void this.router.navigate(['/', this.language.current(), 'search'], q ? { queryParams: { q } } : {});
  }
}
