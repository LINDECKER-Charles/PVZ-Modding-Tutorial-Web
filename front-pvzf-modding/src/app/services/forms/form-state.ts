import { Injectable, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { catchError, finalize, tap } from 'rxjs/operators';

/**
 * État de formulaire signal-first (error / success / loading) factorisé pour
 * les écrans auth/profil. Prérequis de la migration zoneless : aucun champ plat,
 * tout passe par des signals pour rester compatible OnPush sans Zone.js.
 *
 * NON `providedIn: 'root'` : à fournir au niveau du composant via
 * `providers: [FormState]` pour obtenir une instance isolée par écran.
 *
 * Usage :
 * ```ts
 * private readonly state = inject(FormState);
 * private readonly destroyRef = inject(DestroyRef);
 *
 * this.state
 *   .run(this.userRequest.patchUserName(name), {
 *     successMessage: this.translate.instant('profile.editName.success'),
 *     errorMessage: this.translate.instant('profile.editName.error'),
 *   })
 *   .pipe(takeUntilDestroyed(this.destroyRef))
 *   .subscribe();
 * ```
 *
 * `run` ne s'abonne pas lui-même : il retourne l'observable décoré afin que
 * l'appelant le pipe avec `takeUntilDestroyed(destroyRef)` (le service n'a pas
 * accès au contexte d'injection du composant).
 */
@Injectable()
export class FormState {
  readonly error = signal<string | null>(null);
  readonly success = signal<string | null>(null);
  readonly loading = signal(false);

  /** Réinitialise l'état (error/success/loading). */
  public reset(): void {
    this.error.set(null);
    this.success.set(null);
    this.loading.set(false);
  }

  /**
   * Décore un observable : `loading=true` + reset error/success à la
   * souscription, pose `successMessage`/`errorMessage` (déjà traduits) au
   * retour, `loading=false` à la complétion ou à l'erreur.
   *
   * @param obs Source à exécuter.
   * @param opts.onSuccess Callback de succès (effet de bord : reset, redirection…).
   * @param opts.successMessage Message de succès traduit.
   * @param opts.errorMessage Message d'erreur traduit (fallback si `mapError` absent).
   * @param opts.mapError Dérive un message d'erreur depuis l'exception (prioritaire).
   * @returns L'observable décoré, à piper avec `takeUntilDestroyed`.
   */
  public run<T>(
    obs: Observable<T>,
    opts?: {
      onSuccess?: (value: T) => void;
      successMessage?: string;
      errorMessage?: string;
      mapError?: (error: unknown) => string;
    },
  ): Observable<T> {
    this.loading.set(true);
    this.error.set(null);
    this.success.set(null);

    return obs.pipe(
      tap((value) => {
        opts?.onSuccess?.(value);
        if (opts?.successMessage !== undefined) {
          this.success.set(opts.successMessage);
        }
      }),
      catchError((err: unknown) => {
        const message = opts?.mapError?.(err) ?? opts?.errorMessage ?? null;
        this.error.set(message);
        throw err;
      }),
      finalize(() => this.loading.set(false)),
    );
  }
}
