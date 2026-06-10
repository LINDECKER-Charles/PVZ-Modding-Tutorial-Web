import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { Router } from '@angular/router';
import { ToastService } from './toast.service';
import { ToastItem } from '../../models/interface/toast.model';
import { LanguageService } from '../core/language';
import { localizeCommands } from '../../pipes/loc-link.pipe';

@Component({
  selector: 'app-toast-container',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './toast-container.component.html',
  styleUrl: './toast-container.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ToastContainerComponent {
  readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);

  dismiss(id: number): void {
    this.toast.dismiss(id);
  }

  async handleClick(item: ToastItem): Promise<void> {
    if (!item.link) return;

    this.toast.dismiss(item.id);
    // Les liens de notification sont des chemins applicatifs absolus : on les préfixe par la langue.
    const target = localizeCommands(item.link, this.language.current());
    if (typeof target === 'string') {
      await this.router.navigateByUrl(target);
    } else {
      await this.router.navigate(target);
    }
  }
}
