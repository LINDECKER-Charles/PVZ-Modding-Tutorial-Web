/**
 * Narrowing typé des rejets HTTP attrapés en `catch` (donc `unknown`).
 * Factorise le pattern historique `error?.error?.message` / `error?.status`
 * sans recourir à `any` ni présumer d'un `HttpErrorResponse` (les tests
 * rejettent parfois des objets littéraux).
 */

/** Corps d'erreur renvoyé par l'API (ProblemDetails enrichi). */
export interface ApiErrorBody {
  message?: string;
  detail?: string;
  code?: string;
  errorCode?: string;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

/** Corps (`error.error`) du rejet HTTP, ou `undefined` si absent. */
export function apiErrorBody(error: unknown): ApiErrorBody | undefined {
  if (!isRecord(error) || !isRecord(error['error'])) {
    return undefined;
  }
  return error['error'] as ApiErrorBody;
}

/** Message d'erreur API (`error.error.message`), ou `undefined`. */
export function apiErrorMessage(error: unknown): string | undefined {
  const message = apiErrorBody(error)?.message;
  return typeof message === 'string' && message.length > 0 ? message : undefined;
}

/** Statut HTTP du rejet (`error.status`), ou `undefined`. */
export function apiErrorStatus(error: unknown): number | undefined {
  return isRecord(error) && typeof error['status'] === 'number'
    ? (error['status'] as number)
    : undefined;
}
