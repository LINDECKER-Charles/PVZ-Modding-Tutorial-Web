import { Pipe, PipeTransform, inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import {
  NotificationDto,
  notificationTypeKey,
  parseMetadata,
} from '../models/user/notification.model';

/** Libellé d'acteur générique : `actorName` absent (username backend nullable). */
const ACTOR_FALLBACK_KEY = 'notifications.actorFallback';

/**
 * Rend le texte affichable d'une notification : clé `notifications.types.<type>`
 * interpolée avec les paramètres parsés depuis `metadataJson`. Repli sur le champ
 * `message` (fallback anglais backend) si le type est inconnu.
 *
 * `actorName` peut manquer (username backend nullable -> metadata `{"actorName":null}`,
 * dont la valeur est écartée au parsing) : on substitue alors un libellé générique
 * localisé pour ne pas afficher le placeholder `{{actorName}}` brut.
 *
 * Fonction partagée avec le toast temps réel (`NotificationSignalRService`) afin que
 * les chemins REST et push rendent un texte identique.
 */
export function resolveNotificationText(
  translate: TranslateService,
  notif: NotificationDto,
): string {
  const key = notificationTypeKey(notif.type);
  const params = parseMetadata(notif.metadataJson);
  if (!params['actorName']) {
    params['actorName'] = translate.instant(ACTOR_FALLBACK_KEY);
  }
  const translated = translate.instant(key, params);
  return translated === key ? notif.message : translated;
}

/**
 * Pipe impur : se réévalue au changement de langue (la clé traduite change).
 * Délègue à `resolveNotificationText` pour mutualiser le rendu avec le toast temps réel.
 */
@Pipe({
  name: 'notificationText',
  standalone: true,
  pure: false,
})
export class NotificationTextPipe implements PipeTransform {
  private readonly translate = inject(TranslateService);

  transform(notif: NotificationDto | null | undefined): string {
    if (!notif) return '';
    return resolveNotificationText(this.translate, notif);
  }
}
