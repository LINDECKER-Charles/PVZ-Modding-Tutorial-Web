import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { NotificationSignalRService } from './notification-signalr.service';
import { NotificationStoreService } from './notification-store.service';
import { MessagingStoreService } from './messaging-store.service';
import { ToastService } from '../toaster/toast.service';

describe('NotificationSignalRService (plateforme serveur)', () => {
  let service: NotificationSignalRService;
  let store: jasmine.SpyObj<NotificationStoreService>;
  let messaging: jasmine.SpyObj<MessagingStoreService>;

  beforeEach(() => {
    store = jasmine.createSpyObj<NotificationStoreService>('NotificationStoreService', [
      'load',
      'reset',
      'pushIncoming',
    ]);
    messaging = jasmine.createSpyObj<MessagingStoreService>('MessagingStoreService', [
      'load',
      'reset',
      'pushIncoming',
      'applyPresence',
    ]);

    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        NotificationSignalRService,
        { provide: PLATFORM_ID, useValue: 'server' },
        { provide: NotificationStoreService, useValue: store },
        { provide: MessagingStoreService, useValue: messaging },
        ToastService,
      ],
    });
    service = TestBed.inject(NotificationSignalRService);
  });

  it('startConnection : no-op hors navigateur (pas d\'amorçage des stores)', async () => {
    await service.startConnection();
    expect(store.load).not.toHaveBeenCalled();
    expect(messaging.load).not.toHaveBeenCalled();
  });

  it('stopConnection : no-op hors navigateur (pas de reset)', async () => {
    await service.stopConnection();
    expect(store.reset).not.toHaveBeenCalled();
    expect(messaging.reset).not.toHaveBeenCalled();
  });
});
