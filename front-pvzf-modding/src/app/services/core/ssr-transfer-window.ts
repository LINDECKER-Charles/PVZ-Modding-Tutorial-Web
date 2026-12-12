import { APP_BOOTSTRAP_LISTENER, ApplicationRef, Injectable, PLATFORM_ID, Provider, inject, signal } from '@angular/core';
import { DOCUMENT, isPlatformBrowser } from '@angular/common';

/**
 * Fenêtre du cache de transfert HTTP : sur une page rendue côté serveur, les GET émis avant
 * la première stabilité de l'application reçoivent la réponse capturée au rendu SSR — rendue
 * pour un visiteur ANONYME (le SSR ne relaie pas la session). Une donnée propre au lecteur
 * (vote, favori, réactions) lue dans cette fenêtre doit donc être revalidée une fois la
 * session connue (cf. `reloadOnViewerChange`, option `ssrSnapshot`).
 */
@Injectable({ providedIn: 'root' })
export class SsrTransferWindow {
  private readonly appRef = inject(ApplicationRef);
  private readonly open = signal(
    isPlatformBrowser(inject(PLATFORM_ID)) && inject(DOCUMENT).querySelector('[ng-server-context]') !== null,
  );

  /** Vrai tant qu'un GET peut être servi par la réponse SSR anonyme. */
  public isOpen(): boolean {
    return this.open();
  }

  /**
   * Ferme la fenêtre à la première stabilité suivant le bootstrap, comme Angular désactive
   * son cache de transfert (même écoute `APP_BOOTSTRAP_LISTENER`). Plus tôt, l'application
   * paraît déjà stable (aucune tâche en attente) et la fenêtre se fermerait à tort.
   */
  public closeWhenStable(): void {
    if (this.open()) void this.appRef.whenStable().then(() => this.open.set(false));
  }
}

/** Ouvre la fenêtre dès le démarrage et la referme avec le cache de transfert. */
export const provideSsrTransferWindow = (): Provider => ({
  provide: APP_BOOTSTRAP_LISTENER,
  multi: true,
  useFactory: () => {
    const transferWindow = inject(SsrTransferWindow);
    return () => transferWindow.closeWhenStable();
  },
});
