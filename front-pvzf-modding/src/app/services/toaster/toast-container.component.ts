import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from './toast.service';
import { ToastItem } from '../../models/interface/toast.model';

@Component({
  selector: 'app-toast-container',
  standalone: true,
  templateUrl: './toast-container.component.html',
  styleUrl: './toast-container.component.css'
})
export class ToastContainerComponent {
  readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  dismiss(id: number): void {
    this.toast.dismiss(id);
  }

  async handleClick(item: ToastItem): Promise<void> {
    if (!item.link) return;

    this.toast.dismiss(item.id);
    await this.router.navigateByUrl(item.link);
  }
}
