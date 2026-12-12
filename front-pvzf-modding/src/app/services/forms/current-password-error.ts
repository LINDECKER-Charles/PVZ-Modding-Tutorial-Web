import { HttpErrorResponse } from '@angular/common/http';
import { TranslateService } from '@ngx-translate/core';

/** Code renvoyé par `PATCH /api/user` quand le mot de passe actuel est absent ou faux. */
export const CURRENT_PASSWORD_INVALID = 'current_password_invalid';

/**
 * Message d'erreur d'un changement d'identifiants (e-mail, mot de passe) : un mot de passe
 * actuel refusé a son propre message, toute autre erreur retombe sur `fallbackKey`.
 */
export function credentialChangeError(error: unknown, translate: TranslateService, fallbackKey: string): string {
  const code = error instanceof HttpErrorResponse ? (error.error as { code?: unknown } | null)?.code : undefined;
  return translate.instant(code === CURRENT_PASSWORD_INVALID ? 'profile.currentPassword.invalid' : fallbackKey);
}
