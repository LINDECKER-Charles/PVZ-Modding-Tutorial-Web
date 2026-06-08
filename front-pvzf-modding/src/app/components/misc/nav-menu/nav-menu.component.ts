import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostBinding,
  HostListener,
  Input,
  Signal,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';

export type NavMenuAlign = 'start' | 'end';

@Component({
  selector: 'app-nav-menu',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './nav-menu.component.html',
  styleUrl: './nav-menu.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NavMenuComponent {
  @Input({ required: true }) label!: string;
  @Input() align: NavMenuAlign = 'start';
  @Input() icon: string | null = null;

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly router = inject(Router);

  private readonly openSignal = signal(false);
  public readonly open: Signal<boolean> = this.openSignal.asReadonly();

  @HostBinding('class.is-open')
  get hostOpenClass(): boolean {
    return this.openSignal();
  }

  @HostBinding('class.align-end')
  get hostAlignClass(): boolean {
    return this.align === 'end';
  }

  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.close());
  }

  public toggle(): void {
    this.openSignal.update((current) => !current);
  }

  public close(): void {
    this.openSignal.set(false);
  }

  @HostListener('document:click', ['$event'])
  public onDocumentClick(event: MouseEvent): void {
    if (!this.openSignal()) return;
    if (!this.host.nativeElement.contains(event.target as Node)) {
      this.close();
    }
  }

  @HostListener('document:keydown.escape')
  public onEscape(): void {
    if (this.openSignal()) this.close();
  }
}
