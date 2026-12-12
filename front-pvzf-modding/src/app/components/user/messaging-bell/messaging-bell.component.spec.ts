import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TranslateModule } from '@ngx-translate/core';

import { MessagingBellComponent } from './messaging-bell.component';
import { MessagingStoreService } from '../../../services/user/messaging-store.service';

describe('MessagingBellComponent', () => {
  let fixture: ComponentFixture<MessagingBellComponent>;
  let component: MessagingBellComponent;
  let unreadTotal: WritableSignal<number>;

  beforeEach(async () => {
    unreadTotal = signal(0);
    await TestBed.configureTestingModule({
      imports: [MessagingBellComponent, TranslateModule.forRoot()],
      providers: [
        provideHttpClient(withXhr()),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: MessagingStoreService, useValue: { unreadTotal } as unknown as MessagingStoreService },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(MessagingBellComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('hasUnread / badge réagissent au compteur', () => {
    expect(component.hasUnread()).toBeFalse();
    expect(component.badge()).toBe('0');
    unreadTotal.set(3);
    expect(component.hasUnread()).toBeTrue();
    expect(component.badge()).toBe('3');
    unreadTotal.set(120);
    expect(component.badge()).toBe('99+');
  });
});
