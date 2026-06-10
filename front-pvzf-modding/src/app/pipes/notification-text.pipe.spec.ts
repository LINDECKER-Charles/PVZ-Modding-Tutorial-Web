import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';

import { NotificationTextPipe } from './notification-text.pipe';
import { NotificationDto } from '../models/user/notification.model';

function notif(over: Partial<NotificationDto> = {}): NotificationDto {
  return {
    id: 1,
    type: 'topic_comment',
    message: 'fallback message',
    link: null,
    metadataJson: null,
    isRead: false,
    createdAt: '2026-01-01T00:00:00Z',
    ...over,
  };
}

/**
 * Simule `TranslateService.instant` : interpole `{{param}}` depuis la table fournie,
 * renvoie la clé telle quelle si absente (comportement ngx-translate sur clé manquante).
 */
function translateFake(table: Record<string, string>) {
  return (key: string, params?: Record<string, string>): string => {
    const tpl = table[key];
    if (tpl === undefined) return key;
    return tpl.replace(/\{\{(\w+)\}\}/g, (_m, k: string) =>
      params && params[k] !== undefined ? params[k] : `{{${k}}}`,
    );
  };
}

describe('NotificationTextPipe', () => {
  let instantSpy: jasmine.Spy;

  function setup(): NotificationTextPipe {
    instantSpy = jasmine.createSpy('instant');
    TestBed.configureTestingModule({
      providers: [
        NotificationTextPipe,
        { provide: TranslateService, useValue: { instant: instantSpy } },
      ],
    });
    return TestBed.inject(NotificationTextPipe);
  }

  it('null / undefined -> chaine vide', () => {
    const pipe = setup();
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(undefined)).toBe('');
    expect(instantSpy).not.toHaveBeenCalled();
  });

  it('type connu avec actorName : interpole la metadata', () => {
    const pipe = setup();
    instantSpy.and.callFake(
      translateFake({ 'notifications.types.topic_comment': '{{actorName}} a commenté' }),
    );
    expect(pipe.transform(notif({ metadataJson: '{"actorName":"Alice"}' }))).toBe(
      'Alice a commenté',
    );
  });

  it('actorName absent (metadata null) : repli sur le libellé générique localisé', () => {
    const pipe = setup();
    instantSpy.and.callFake(
      translateFake({
        'notifications.actorFallback': 'Quelqu\'un',
        'notifications.types.friend_request': '{{actorName}} vous a envoyé une demande d\'ami',
      }),
    );
    expect(pipe.transform(notif({ type: 'friend_request', metadataJson: null }))).toBe(
      'Quelqu\'un vous a envoyé une demande d\'ami',
    );
  });

  it('actorName null dans la metadata : repli sur le libellé générique', () => {
    const pipe = setup();
    instantSpy.and.callFake(
      translateFake({
        'notifications.actorFallback': 'Quelqu\'un',
        'notifications.types.friend_accept': '{{actorName}} a accepté votre demande',
      }),
    );
    expect(pipe.transform(notif({ type: 'friend_accept', metadataJson: '{"actorName":null}' }))).toBe(
      'Quelqu\'un a accepté votre demande',
    );
  });

  it('cle non traduite (retour = cle) : repli sur message backend', () => {
    const pipe = setup();
    instantSpy.and.callFake(translateFake({ 'notifications.actorFallback': 'Quelqu\'un' }));
    expect(pipe.transform(notif({ type: 'unknown_type', message: 'repli FR' }))).toBe('repli FR');
  });

  it('metadataJson invalide : type interpolé sans crash, actorName replié', () => {
    const pipe = setup();
    instantSpy.and.callFake(
      translateFake({
        'notifications.actorFallback': 'Quelqu\'un',
        'notifications.types.topic_comment': '{{actorName}} a commenté',
      }),
    );
    expect(pipe.transform(notif({ metadataJson: 'not-json' }))).toBe('Quelqu\'un a commenté');
  });
});
