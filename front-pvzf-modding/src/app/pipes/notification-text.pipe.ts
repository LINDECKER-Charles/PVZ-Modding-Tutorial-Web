import { Pipe, PipeTransform, inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import {
  NotificationDto,
  notificationTypeKey,
  parseMetadata,
} from '../models/user/notification.model';

/**
 * Rend le texte affichable d'une notification : clé `notifications.types.<type>`
 * interpolée avec les paramètres parsés depuis `metadataJson`. Repli sur le champ
 * `message` (fallback anglais backend) si le type est inconnu.
 *
 * Impur : se réévalue au changement de langue (la clé traduite change).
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
    const key = notificationTypeKey(notif.type);
    const translated = this.translate.instant(key, parseMetadata(notif.metadataJson));
    return translated === key ? notif.message : translated;
  }
}
