import { EmptyError, Observable, take } from 'rxjs';

type Settled<T> = { ok: true; value: T } | { ok: false; error: unknown };

/**
 * Première valeur d'un observable, rendue SANS céder la main quand il émet de façon
 * synchrone ; une promesse sinon (requête réseau).
 *
 * Raison d'être : à l'hydratation, HttpClient sert les réponses du cache de transfert
 * SSR de façon synchrone. Un `await firstValueFrom(...)` dans `ngOnInit` repousse leur
 * application à une microtâche, APRÈS le premier passage du template client : celui-ci
 * voit encore l'état « chargement », Angular détruit le DOM rendu par le serveur pour
 * afficher le squelette puis recrée le contenu (LCP rejoué, décalages de mise en page).
 *
 * L'appelant n'attend la valeur que si c'est une promesse, sans quoi `await` réintroduit
 * la microtâche :
 *
 *   const pending = firstValueSync(source$);
 *   const value = pending instanceof Promise ? await pending : pending;
 *
 * Même contrat que `firstValueFrom` : une erreur synchrone est relancée telle quelle, un
 * observable terminé sans valeur échoue en `EmptyError`.
 */
export function firstValueSync<T>(source: Observable<T>): T | Promise<T> {
  // Assigné dans les callbacks d'abonnement : l'analyse de flux de TS ne le voit pas.
  let settled = undefined as Settled<T> | undefined;
  let resolve!: (value: T) => void;
  let reject!: (error: unknown) => void;
  const pending = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });

  source.pipe(take(1)).subscribe({
    next: (value) => {
      settled = { ok: true, value };
      resolve(value);
    },
    error: (error: unknown) => {
      settled = { ok: false, error };
      reject(error);
    },
    complete: () => {
      if (settled) return;
      const error = new EmptyError();
      settled = { ok: false, error };
      reject(error);
    },
  });

  if (!settled) return pending;
  // Résolue de façon synchrone : la promesse n'est jamais consommée, son rejet non plus.
  pending.catch(() => undefined);
  if (settled.ok) return settled.value;
  throw settled.error;
}
