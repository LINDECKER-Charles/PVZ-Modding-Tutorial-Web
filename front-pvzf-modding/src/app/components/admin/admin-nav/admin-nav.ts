import {ChangeDetectionStrategy, Component, inject, signal} from '@angular/core';

import {Router} from '@angular/router';
import {TranslateModule} from '@ngx-translate/core';
import { siteConfig } from '../../../site.config';
import { LanguageService } from '../../../services/core/language';
import { localizeCommands } from '../../../pipes/loc-link.pipe';
import { AuthService } from '../../../services/request/auth.service';

@Component({
  selector: 'app-admin-nav',
  imports: [TranslateModule],
  templateUrl: './admin-nav.html',
  styleUrl: './admin-nav.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminNav {
  public readonly isOpen = signal(false);
  protected readonly appName = siteConfig.name;

  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);
  private readonly auth = inject(AuthService);

  /** Les sections purement administratives ne sont visibles que pour ADMIN+. */
  protected readonly isAdmin = this.auth.isAdminSignal;
  /** Sections d'infrastructure (sauvegardes) : SUPER_ADMIN seulement. */
  protected readonly isSuperAdmin = this.auth.isSuperAdminSignal;

  public toggleMenu(): void {
    this.isOpen.update((open) => !open);
  }

  public closeMenu(): void {
    this.isOpen.set(false);
  }

  public navigateTo(path: string): void {
    this.router.navigate(localizeCommands(path, this.language.current()) as unknown[]);
    this.closeMenu();
  }

  public isActive(path: string): boolean {
    // L'URL courante est préfixée (`/<lang>/admin/...`) : on compare sans le préfixe.
    const url = this.stripLang(this.router.url);
    if (path === '/admin/users') {
      return url === '/admin/users'
        || url.startsWith('/admin/users/')
        || url.startsWith('/admin/user/');
    }
    return url === path || url.startsWith(path + '/');
  }

  private stripLang(url: string): string {
    const match = /^\/[^/?#]+(\/[^?#]*)?/.exec(url);
    const rest = match?.[1];
    return rest ? rest.replace(/[?#].*$/, '') : '/';
  }
}
