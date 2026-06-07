import { Component, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { NavBarComponent } from './components/misc/nav-bar/nav-bar.component';
import { FooterComponent } from './components/misc/footer/footer.component';
import { Theme } from './services/core/theme';
import { CommonModule } from '@angular/common';
import { MetaService } from './services/meta/meta.service';
import { filter, map, mergeMap } from 'rxjs';
import { AuthService } from './services/request/auth.service';
import { ToastContainerComponent } from './services/toaster/toast-container.component';
import { siteConfig } from './site.config';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, NavBarComponent, FooterComponent, CommonModule, ToastContainerComponent],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App implements OnInit {
  protected readonly title = signal(siteConfig.name);
  public theme = inject(Theme);

  private readonly metaService = inject(MetaService);
  private readonly router = inject(Router);
  private readonly auth: AuthService = inject(AuthService);
  private readonly activatedRoute = inject(ActivatedRoute);

  async ngOnInit() {
    this.auth.ensureSession().subscribe({
      error: (err) => {
        console.error('Init auth failed', err);
      }
    });

    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        map(() => this.activatedRoute),
        map((route) => {
          while (route.firstChild) route = route.firstChild;
          return route;
        }),
        filter((route) => route.outlet === 'primary'),
        mergeMap((route) => route.data)
      )
      .subscribe((event) => {
        this.metaService.updateTitle(event['title'] ?? siteConfig.name);
        this.metaService.updateDescription(event['description']);
        this.metaService.updateCanonical(event['canonical']);
        this.metaService.updateRobots(event['robots']);

        this.metaService.updateOgTitle(event['ogTitle']);
        this.metaService.updateOgDescription(event['ogDescription']);
        this.metaService.updateOgImage(event['ogImage']);
        this.metaService.updateOgUrl(event['ogUrl']);
        this.metaService.updateOgType(event['ogType']);
      });
  }
}
