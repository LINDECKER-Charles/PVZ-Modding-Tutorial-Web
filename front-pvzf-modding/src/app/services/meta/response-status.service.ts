import { inject, Injectable, RESPONSE_INIT } from '@angular/core';

/**
 * Code HTTP de la réponse rendue côté serveur. Angular SSR construit la réponse après
 * stabilisation de l'application (appels HTTP compris) : un statut posé à l'issue d'un
 * chargement asynchrone (contenu introuvable, API indisponible) est donc bien émis.
 * Sans effet dans le navigateur (`RESPONSE_INIT` n'y est pas fourni).
 */
@Injectable({ providedIn: 'root' })
export class ResponseStatusService {
  private readonly responseInit = inject(RESPONSE_INIT, { optional: true });

  /** Page ou contenu inexistant : vrai 404 au lieu d'une page vide en 200. */
  notFound(): void {
    this.set(404);
  }

  /** Données indispensables à la page indisponibles : 503, à retenter par les robots. */
  unavailable(): void {
    this.set(503);
  }

  private set(status: number): void {
    if (this.responseInit) {
      this.responseInit.status = status;
    }
  }
}
