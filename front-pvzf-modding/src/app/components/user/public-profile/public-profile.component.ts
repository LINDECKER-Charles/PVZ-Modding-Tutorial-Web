import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { UserRequestService } from '../../../services/request/user/user-request.service';
import { TopicService } from '../../../services/request/forum/topic.service';
import { ModuleService } from '../../../services/request/tutorial/module.service';
import { MetaService } from '../../../services/meta/meta.service';
import { buildSiteUrl, siteConfig } from '../../../site.config';
import { PublicProfileModel } from '../../../models/user/user.model';
import { TopicListItem } from '../../../models/forum/forum.model';
import { ModuleListItem } from '../../../models/tutorial/tutorial.model';
import { Roles } from '../../../models/user/roles';
import { RevealDirective } from '../../../directives/reveal.directive';
import { AvatarComponent } from '../../shared/avatar/avatar.component';
import { SupporterBadgeComponent } from '../../shared/supporter-badge/supporter-badge.component';
import { RoleBadgeComponent } from '../../shared/role-badge/role-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

/** État d'une section asynchrone (topics / modules) du profil public. */
type SectionState = 'loading' | 'ready' | 'error';

@Component({
  selector: 'app-public-profile',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    RevealDirective,
    AvatarComponent,
    SupporterBadgeComponent,
    RoleBadgeComponent,
    EmptyStateComponent,
    PvzfSpriteComponent,
    TranslateModule,
    LocLinkPipe,
  ],
  templateUrl: './public-profile.component.html',
  styleUrl: './public-profile.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PublicProfileComponent implements OnInit {

  public readonly profile = signal<PublicProfileModel | null>(null);
  public readonly loading = signal<boolean>(true);
  public readonly notFound = signal<boolean>(false);
  /** Vrai si l'API a répondu 403 : le profil existe mais est privé (≠ introuvable). */
  public readonly isPrivate = signal<boolean>(false);

  public readonly topics = signal<TopicListItem[]>([]);
  public readonly topicsState = signal<SectionState>('loading');

  /** Vrai si le profil affiché est modérateur (seul cas où l'on liste les tutoriels). */
  public readonly isModdeur = signal<boolean>(false);
  public readonly modules = signal<ModuleListItem[]>([]);
  public readonly modulesState = signal<SectionState>('loading');

  private static readonly AUTHOR_TOPICS_LIMIT = 50;

  private route = inject(ActivatedRoute);
  private userService = inject(UserRequestService);
  private topicService = inject(TopicService);
  private moduleService = inject(ModuleService);
  private destroyRef = inject(DestroyRef);
  private meta = inject(MetaService);
  private translate = inject(TranslateService);

  public ngOnInit(): void {
    this.route.paramMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(params => {
        const slug = (params.get('slug') ?? '').toLowerCase();
        if (!slug) {
          this.isPrivate.set(false);
          this.notFound.set(true);
          this.loading.set(false);
          this.applyNotFoundSeo();
          return;
        }
        this.loadProfile(slug);
      });
  }

  private loadProfile(slug: string): void {
    this.loading.set(true);
    this.notFound.set(false);
    this.isPrivate.set(false);
    this.resetSections();

    this.userService.getPublicProfile(slug)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (profile) => {
          this.profile.set(profile);
          this.loading.set(false);
          this.isModdeur.set(profile.role === Roles.Moddeur);
          this.applyProfileSeo(profile, slug);
          this.loadTopics(slug);
          if (this.isModdeur())
            this.loadModules(slug);
        },
        error: (err: unknown) => {
          // 403 = profil privé (existe mais non public) ; tout le reste = introuvable.
          const isPrivate = err instanceof HttpErrorResponse && err.status === 403;
          this.profile.set(null);
          this.isPrivate.set(isPrivate);
          this.notFound.set(!isPrivate);
          this.loading.set(false);
          this.applyNotFoundSeo();
        }
      });
  }

  /**
   * SEO du profil public : titre/description par utilisateur, carte de partage
   * (OG/Twitter, type `profile`, image = avatar avec repli logo) et JSON-LD
   * `ProfilePage`/`Person`. La route reste noindex (posée par App) ; on confirme
   * ici le robots pour la cohérence. Objectif : un aperçu de partage social propre.
   */
  private applyProfileSeo(profile: PublicProfileModel, slug: string): void {
    const name = profile.username?.trim() || slug;
    const site = siteConfig.name;
    const title = `${name} - ${site}`;
    const description = this.translate.instant('seo.publicProfile.description', { username: name, site });
    const url = buildSiteUrl(`/profil/${slug}`);
    // Le placeholder par défaut (pdpPath non uploadé) ne correspond à aucun fichier servi.
    const avatarPath = profile.hasAvatar && profile.pdpPath ? profile.pdpPath : null;
    const image = buildSiteUrl(avatarPath ?? siteConfig.defaultOgImagePath);
    const imageAlt = `${name} - ${site}`;

    this.meta.updateTitle(title);
    this.meta.updateDescription(description);
    this.meta.updateCanonical(url);
    this.meta.updateRobots('noindex, nofollow');

    this.meta.updateOgTitle(title);
    this.meta.updateOgDescription(description);
    this.meta.updateOgUrl(url);
    this.meta.updateOgType('profile');
    this.meta.updateOgImage(image, imageAlt);

    this.meta.updateTwitterCard('summary');
    this.meta.updateTwitterTitle(title);
    this.meta.updateTwitterDescription(description);
    this.meta.updateTwitterImage(image);

    this.meta.setJsonLd('content', {
      '@context': 'https://schema.org',
      '@type': 'ProfilePage',
      mainEntity: {
        '@type': 'Person',
        name,
        url,
        identifier: slug,
        ...(avatarPath ? { image } : {}),
      },
    });
  }

  /** Profil introuvable ou privé : pas d'indexation, pas de données structurées. */
  private applyNotFoundSeo(): void {
    this.meta.updateRobots('noindex, nofollow');
    this.meta.clearJsonLd();
  }

  private loadTopics(slug: string): void {
    this.topicsState.set('loading');
    this.topicService.list({ author: slug, allLanguages: true, limit: PublicProfileComponent.AUTHOR_TOPICS_LIMIT })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => {
          this.topics.set(page.items);
          this.topicsState.set('ready');
        },
        error: () => this.topicsState.set('error'),
      });
  }

  private loadModules(slug: string): void {
    this.modulesState.set('loading');
    this.moduleService.listByAuthor(slug)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (modules) => {
          this.modules.set(modules);
          this.modulesState.set('ready');
        },
        error: () => this.modulesState.set('error'),
      });
  }

  private resetSections(): void {
    this.topics.set([]);
    this.topicsState.set('loading');
    this.isModdeur.set(false);
    this.modules.set([]);
    this.modulesState.set('loading');
  }
}
