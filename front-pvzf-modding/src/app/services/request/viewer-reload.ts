import { computed, effect, inject, signal, untracked } from '@angular/core';

import { AuthService } from './auth.service';
import { SsrTransferWindow } from '../core/ssr-transfer-window';

/** Ce qui, chez le lecteur, change la réponse d'une page : session ouverte et accès MODDER+. */
export interface Viewer {
  readonly logged: boolean;
  readonly moddeur: boolean;
}

export interface ViewerCaptureOptions {
  /**
   * Le chargement peut être servi par le cache de transfert SSR (URL identique pour tout
   * lecteur) : tant que la fenêtre est ouverte, la réponse est retenue comme anonyme, et un
   * lecteur connecté déclenche une revalidation. Le rechargement doit alors contourner le
   * cache (requête `fresh`), sans quoi il relirait la même réponse anonyme.
   */
  readonly ssrSnapshot?: boolean;
}

export interface ViewerReload {
  /**
   * Lecteur courant (valeur renvoyée), retenu comme celui de la réponse en cours de
   * chargement. À appeler de façon synchrone au début de chaque chargement, avant tout `await`.
   */
  capture(options?: ViewerCaptureOptions): Viewer;
}

const ANONYMOUS: Viewer = { logged: false, moddeur: false };

const sameViewer = (a: Viewer, b: Viewer): boolean => a.logged === b.logged && a.moddeur === b.moddeur;

/**
 * Recharge une page dont la réponse dépend du lecteur (brouillons visibles, progression,
 * navigation précédent/suivant) quand ce lecteur change après un chargement.
 *
 * Cas principal : la session est restaurée après l'hydratation (`AuthService.ensureSession`).
 * Sur un chargement direct, le premier rendu reprend la réponse SSR anonyme du transfer cache
 * (hydratation fidèle) ; dès que la session est tranchée (statut authenticated/anonymous), la
 * page recharge une fois pour le vrai lecteur. Couvre aussi connexion, déconnexion et
 * changement de rôle. Les états transitoires (`loading` pendant un refresh) sont ignorés.
 *
 * Le rechargement peut partir pendant un chargement encore en vol : l'appelant doit écarter
 * les réponses périmées (jeton de chargement). Contexte d'injection requis.
 */
export function reloadOnViewerChange(reload: () => unknown): ViewerReload {
  const auth = inject(AuthService);
  const transferWindow = inject(SsrTransferWindow);
  const current = computed<Viewer>(
    () => ({ logged: auth.isLoggedSignal(), moddeur: auth.isModdeurSignal() }),
    { equal: sameViewer },
  );
  const loadedFor = signal<Viewer | null>(null);

  effect(() => {
    const last = loadedFor();
    if (last === null || !auth.isReadySignal() || sameViewer(last, current())) return;
    untracked(() => void reload());
  });

  return {
    capture: (options) => {
      const viewer = untracked(current);
      loadedFor.set(options?.ssrSnapshot && transferWindow.isOpen() ? ANONYMOUS : viewer);
      return viewer;
    },
  };
}
