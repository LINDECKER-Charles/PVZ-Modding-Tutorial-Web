import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { PLATFORM_ID } from '@angular/core';
import { Router } from '@angular/router';

import { AuthService } from './auth.service';
import { NotificationSignalRService } from '../user/notification-signalr.service';

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  let router: { url: string; navigate: jasmine.Spy };
  let signalR: jasmine.SpyObj<Pick<NotificationSignalRService, 'startConnection' | 'stopConnection'>>;

  beforeEach(() => {
    router = {
      url: '/en/login',
      navigate: jasmine.createSpy('navigate').and.resolveTo(true)
    };
    signalR = jasmine.createSpyObj<Pick<NotificationSignalRService, 'startConnection' | 'stopConnection'>>(
      'NotificationSignalRService',
      ['startConnection', 'stopConnection']
    );
    signalR.startConnection.and.resolveTo();
    signalR.stopConnection.and.resolveTo();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: router },
        { provide: PLATFORM_ID, useValue: 'browser' },
        { provide: NotificationSignalRService, useValue: signalR }
      ]
    });

    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('restores the user during refresh and leaves guest-only routes', () => {
    let result: boolean | undefined;

    service.refresh().subscribe((value) => {
      result = value;
    });

    httpMock.expectOne((req) => req.method === 'POST' && req.url.endsWith('/api/auth/refresh')).flush({});
    httpMock.expectOne((req) => req.method === 'GET' && req.url.endsWith('/api/auth')).flush({
      email: 'test@example.com',
      role: 'USER'
    });

    expect(result).toBeTrue();
    expect(service.isLogged()).toBeTrue();
    expect(service.isAdmin()).toBeFalse();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'profil']);
    expect(signalR.startConnection).toHaveBeenCalled();
  });
});
