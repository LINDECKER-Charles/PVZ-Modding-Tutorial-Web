import { isPlatformBrowser } from '@angular/common';
import { Directive, ElementRef, OnChanges, PLATFORM_ID, SecurityContext, inject, input } from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';

/**
 * `[innerHTML]` qui préserve le DOM rendu par le serveur.
 *
 * À l'hydratation, Angular réapplique chaque liaison de propriété : `[innerHTML]` reconstruit
 * alors un sous-arbre déjà présent (repeint et nouvel élément LCP, décalages de mise en page,
 * sélection perdue). Ici, la première écriture est sautée quand l'hôte porte déjà exactement
 * ce HTML ; à la moindre différence, ou hors navigateur, le HTML est écrit : le contenu
 * client fait foi.
 *
 * Sécurité identique à `[innerHTML]` : une chaîne passe par le sanitizer d'Angular, une valeur
 * `SafeHtml` est déballée telle quelle.
 */
@Directive({ selector: '[appInnerHtml]' })
export class InnerHtmlDirective implements OnChanges {
  readonly appInnerHtml = input<string | SafeHtml | null | undefined>();

  private readonly host: HTMLElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly sanitizer = inject(DomSanitizer);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private firstWrite = true;

  ngOnChanges(): void {
    const html = this.sanitizer.sanitize(SecurityContext.HTML, this.appInnerHtml() ?? '') ?? '';
    const keepServerDom = this.firstWrite && this.isBrowser && this.host.hasChildNodes() && this.hostHolds(html);
    this.firstWrite = false;

    if (!keepServerDom) {
      this.host.innerHTML = html;
    }
  }

  /** Compare après passage par le même parseur ; `<template>` : analyse inerte (aucun chargement). */
  private hostHolds(html: string): boolean {
    const probe = this.host.ownerDocument.createElement('template');
    probe.innerHTML = html;
    return probe.innerHTML === this.host.innerHTML;
  }
}
