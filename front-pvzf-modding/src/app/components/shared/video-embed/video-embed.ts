import {
  ChangeDetectionStrategy,
  Component,
  Input,
  computed,
  inject,
  signal,
} from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { TranslateModule } from '@ngx-translate/core';

import { VideoProvider } from '../../../models/tutorial/tutorial.model';
import { buildEmbedUrl, parseVideoUrl } from './video-url';

/**
 * Intègre une vidéo YouTube/Vimeo de façon sûre, en 16:9 responsive.
 *
 * Sécurité : aucune iframe arbitraire. On ne fait confiance qu'à une URL d'embed
 * canonique construite à partir d'un provider whitelisté + d'un id validé
 * (extrait du back, ou parsé côté client à partir de `videoUrl` en fallback).
 * `bypassSecurityTrustResourceUrl` n'est appliqué QUE sur cette URL construite,
 * jamais sur l'entrée brute. Si provider/id manquent ou sont inconnus, on rend
 * un lien sûr plutôt qu'une iframe.
 */
@Component({
  selector: 'app-video-embed',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './video-embed.html',
  styleUrl: './video-embed.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VideoEmbedComponent {
  private readonly sanitizer = inject(DomSanitizer);

  @Input() set provider(value: VideoProvider | null | undefined) {
    this.providerSignal.set(value ?? null);
  }
  @Input() set videoId(value: string | null | undefined) {
    this.videoIdSignal.set(value ?? null);
  }
  @Input() set videoUrl(value: string | null | undefined) {
    this.videoUrlSignal.set(value ?? null);
  }
  @Input() set title(value: string | null | undefined) {
    this.titleSignal.set(value ?? '');
  }

  private readonly providerSignal = signal<VideoProvider | null>(null);
  private readonly videoIdSignal = signal<string | null>(null);
  private readonly videoUrlSignal = signal<string | null>(null);
  private readonly titleSignal = signal<string>('');

  protected readonly videoTitle = computed(() => this.titleSignal());
  protected readonly originalUrl = computed(() => this.videoUrlSignal());

  /** provider+id résolus : priorité aux champs back, fallback parsing client. */
  private readonly resolved = computed<{ provider: VideoProvider; videoId: string } | null>(() => {
    const provider = this.providerSignal();
    const id = this.videoIdSignal();
    if (provider && id) return { provider, videoId: id };
    return parseVideoUrl(this.videoUrlSignal());
  });

  protected readonly embedUrl = computed<SafeResourceUrl | null>(() => {
    const r = this.resolved();
    if (!r) return null;
    const url = buildEmbedUrl(r.provider, r.videoId);
    return url ? this.sanitizer.bypassSecurityTrustResourceUrl(url) : null;
  });
}
