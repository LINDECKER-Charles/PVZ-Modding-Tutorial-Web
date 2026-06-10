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

  it('type connu : rend la cle traduite avec metadata parsee', () => {
    const pipe = setup();
    instantSpy.and.returnValue('Alice a commente');
    const result = pipe.transform(notif({ metadataJson: '{"actor":"Alice"}' }));

    expect(result).toBe('Alice a commente');
    expect(instantSpy).toHaveBeenCalledWith('notifications.types.topic_comment', { actor: 'Alice' });
  });

  it('cle non traduite (retour = cle) : repli sur message backend', () => {
    const pipe = setup();
    instantSpy.and.callFake((key: string) => key); // simule type inconnu
    const result = pipe.transform(notif({ type: 'unknown_type', message: 'repli FR' }));

    expect(result).toBe('repli FR');
    expect(instantSpy).toHaveBeenCalledWith('notifications.types.unknown_type', {});
  });

  it('metadataJson invalide -> params vides', () => {
    const pipe = setup();
    instantSpy.and.returnValue('texte');
    pipe.transform(notif({ metadataJson: 'not-json' }));
    expect(instantSpy).toHaveBeenCalledWith('notifications.types.topic_comment', {});
  });
});
