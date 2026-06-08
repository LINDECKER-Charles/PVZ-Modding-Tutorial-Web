import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, inject } from '@angular/core';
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
  styleUrl: './public-profile.component.css'
})
export class PublicProfileComponent implements OnInit, OnDestroy {

  public profile: PublicProfileModel | null = null;
  public pdpUrl: string | null = null;
  public loading: boolean = true;
  public notFound: boolean = false;

  private route = inject(ActivatedRoute);
  private userService = inject(UserRequestService);

  public ngOnInit(): void {
    this.route.paramMap.subscribe(params => {
      const slug = (params.get('slug') ?? '').toLowerCase();
      if (!slug) {
        this.notFound = true;
        this.loading = false;
        return;
      }
      this.loadProfile(slug);
    });
  }

  public ngOnDestroy(): void {
    this.revokePdpUrl();
  }

  private loadProfile(slug: string): void {
    this.loading = true;
    this.notFound = false;
    this.revokePdpUrl();

    this.userService.getPublicProfile(slug).subscribe({
      next: (profile) => {
        this.profile = profile;
        this.loading = false;
        this.loadPdp(slug);
      },
      error: () => {
        this.profile = null;
        this.notFound = true;
        this.loading = false;
      }
    });
  }

  private loadPdp(slug: string): void {
    this.userService.getPublicProfilePdp(slug).subscribe({
      next: (blob) => {
        this.pdpUrl = URL.createObjectURL(blob);
      },
      error: () => {
        this.pdpUrl = null;
      }
    });
  }

  private revokePdpUrl(): void {
    if (this.pdpUrl) {
      URL.revokeObjectURL(this.pdpUrl);
      this.pdpUrl = null;
    }
  }
}
