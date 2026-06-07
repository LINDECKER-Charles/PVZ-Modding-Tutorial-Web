import { Injectable, signal } from '@angular/core';
import { ToastItem, ToastType } from '../../models/interface/toast.model';

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly _toasts = signal<ToastItem[]>([]);
  readonly toasts = this._toasts.asReadonly();

  private idCounter = 0;
  private readonly defaultDuration = 3000;

  show(
    type: ToastType,
    message: string,
    duration = this.defaultDuration,
    link?: string | null
  ): void {
    const id = ++this.idCounter;

    const toast: ToastItem = {
      id,
      type,
      message,
      duration,
      link: link ?? null
    };

    this._toasts.update(list => [...list, toast]);

    if (duration > 0) {
      window.setTimeout(() => this.dismiss(id), duration);
    }
  }

  success(message: string, duration?: number, link?: string | null): void {
    this.show('success', message, duration, link);
  }

  error(message: string, duration?: number, link?: string | null): void {
    this.show('error', message, duration, link);
  }

  warning(message: string, duration?: number, link?: string | null): void {
    this.show('warning', message, duration, link);
  }

  info(message: string, duration?: number, link?: string | null): void {
    this.show('info', message, duration, link);
  }

  dismiss(id: number): void {
    this._toasts.update(list => list.filter(t => t.id !== id));
  }

  clear(): void {
    this._toasts.set([]);
  }
}
