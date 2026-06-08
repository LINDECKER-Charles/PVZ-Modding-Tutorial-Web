import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { UserRequestService } from '../../../services/request/user/user-request.service';
import { PublicProfileModel } from '../../../models/user/user.model';
import { RevealDirective } from '../../../directives/reveal.directive';
import { SupporterBadgeComponent } from '../../shared/supporter-badge/supporter-badge.component';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-public-profile',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, SupporterBadgeComponent, TranslateModule,  LocLinkPipe],
  templateUrl: './public-profile.component.html',
  styleUrl: './public-profile.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PublicProfileComponent implements OnInit {

  public readonly profile = signal<PublicProfileModel | null>(null);
  public readonly pdpUrl = signal<string | null>(null);
  public readonly loading = signal<boolean>(true);
  public readonly notFound = signal<boolean>(false);

  private route = inject(ActivatedRoute);
  private userService = inject(UserRequestService);
  private destroyRef = inject(DestroyRef);

  constructor() {
    this.destroyRef.onDestroy(() => this.revokePdpUrl());
  }

  public ngOnInit(): void {
    this.route.paramMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(params => {
        const slug = (params.get('slug') ?? '').toLowerCase();
        if (!slug) {
          this.notFound.set(true);
          this.loading.set(false);
          return;
        }
        this.loadProfile(slug);
      });
  }

  private loadProfile(slug: string): void {
    this.loading.set(true);
    this.notFound.set(false);
    this.revokePdpUrl();

    this.userService.getPublicProfile(slug)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (profile) => {
          this.profile.set(profile);
          this.loading.set(false);
          this.loadPdp(slug);
        },
        error: () => {
          this.profile.set(null);
          this.notFound.set(true);
          this.loading.set(false);
        }
      });
  }

  private loadPdp(slug: string): void {
    this.userService.getPublicProfilePdp(slug)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (blob) => {
          this.pdpUrl.set(URL.createObjectURL(blob));
        },
        error: () => {
          this.pdpUrl.set(null);
        }
      });
  }

  private revokePdpUrl(): void {
    const url = this.pdpUrl();
    if (url) {
      URL.revokeObjectURL(url);
      this.pdpUrl.set(null);
    }
  }
}
