import { DOCUMENT, inject, Injectable } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';

@Injectable({
  providedIn: 'root',
})
export class MetaService {
  private readonly meta = inject(Meta);
  private readonly title = inject(Title);
  private readonly document = inject(DOCUMENT);

  updateTitle(value: string): void {
    this.title.setTitle(value);
  }

  updateDescription(value: string): void {
    this.meta.updateTag({ name: 'description', content: value });
  }

  updateCanonical(value: string): void {
    let link = this.document.querySelector<HTMLLinkElement>("link[rel='canonical']");

    if (!link) {
      link = this.document.createElement('link');
      link.setAttribute('rel', 'canonical');
      this.document.head.appendChild(link);
    }

    link.setAttribute('href', value);
  }

  updateRobots(value: string): void {
    this.meta.updateTag({ name: 'robots', content: value });
  }

  updateOgTitle(value: string): void {
    this.meta.updateTag({ property: 'og:title', content: value });
  }

  updateOgDescription(value: string): void {
    this.meta.updateTag({ property: 'og:description', content: value });
  }

  updateOgUrl(value: string): void {
    this.meta.updateTag({ property: 'og:url', content: value });
  }

  updateOgImage(value: string): void {
    this.meta.updateTag({ property: 'og:image', content: value });
  }

  updateOgType(value: string): void {
    this.meta.updateTag({ property: 'og:type', content: value });
  }

  updateTwitterTitle(value: string): void {
    this.meta.updateTag({ name: 'twitter:title', content: value });
  }

  updateTwitterDescription(value: string): void {
    this.meta.updateTag({ name: 'twitter:description', content: value });
  }

  updateTwitterCard(value: string): void {
    this.meta.updateTag({ name: 'twitter:card', content: value });
  }

  updateTwitterImage(value: string): void {
    this.meta.updateTag({ name: 'twitter:image', content: value });
  }
}
