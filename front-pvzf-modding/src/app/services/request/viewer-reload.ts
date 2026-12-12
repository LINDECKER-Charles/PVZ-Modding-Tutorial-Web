import { computed, effect, inject, signal, untracked } from '@angular/core';

import { AuthService } from './auth.service';

/** Ce qui, chez le lecteur, change la réponse d'une page : session ouverte et accès MODDER+. */
export interface Viewer {
  readonly logged: boolean;
  readonly moddeur: boolean;
}

export interface ViewerReload {
  /**
   * Lecteur courant, retenu comme celui de la réponse en cours de chargement. À appeler
   * de façon synchrone au début de chaque chargement, avant tout `await`.
   */
  capture(): Viewer;
}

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
    capture: () => {
      const viewer = untracked(current);
      loadedFor.set(viewer);
      return viewer;
    },
  };
}
