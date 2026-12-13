import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { NotificationBellComponent } from './notification-bell.component';
import { NotificationStoreService } from '../../../services/user/notification-store.service';
import { LanguageService } from '../../../services/core/language';
import { NotificationDto } from '../../../models/user/notification.model';

function notif(p: Partial<NotificationDto> & { id: number }): NotificationDto {
  return {
    type: 'topic_comment',
    message: 'm',
    link: null,
    metadataJson: null,
    isRead: false,
    createdAt: new Date().toISOString(),
    ...p,
  };
}

describe('NotificationBellComponent', () => {
  let fixture: ComponentFixture<NotificationBellComponent>;
  let component: NotificationBellComponent;
  let preview: WritableSignal<NotificationDto[]>;
  let unreadCount: WritableSignal<number>;
  let markRead: jasmine.Spy;
  let markAllRead: jasmine.Spy;

  beforeEach(async () => {
    preview = signal<NotificationDto[]>([]);
    unreadCount = signal(0);
    markRead = jasmine.createSpy('markRead').and.resolveTo();
    markAllRead = jasmine.createSpy('markAllRead').and.resolveTo();

    const store = { preview, unreadCount, markRead, markAllRead } as unknown as NotificationStoreService;

    await TestBed.configureTestingModule({
      imports: [NotificationBellComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        { provide: NotificationStoreService, useValue: store },
        { provide: LanguageService, useValue: { current: signal('fr') } as unknown as LanguageService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(NotificationBellComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('hasUnread / badge réagissent au compteur', () => {
    expect(component.hasUnread()).toBeFalse();
    expect(component.badge()).toBe('0');
    unreadCount.set(5);
    expect(component.hasUnread()).toBeTrue();
    expect(component.badge()).toBe('5');
    unreadCount.set(150);
    expect(component.badge()).toBe('99+');
  });

  it('badge visible hors du bouton : le nom accessible porte seul le nombre exact', () => {
    unreadCount.set(150);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    const button = host.querySelector('.bell-btn')!;
    const badge = host.querySelector('.bell-badge')!;
    expect(badge.textContent?.trim()).toBe('99+');
    expect(button.contains(badge)).toBeFalse();
    expect(button.textContent?.trim()).toBe('');
    expect(button.getAttribute('aria-label')).toContain('notifications.bell.aria');
  });

  it('toggle / close', () => {
    component.toggle();
    expect(component.open()).toBeTrue();
    component.close();
    expect(component.open()).toBeFalse();
  });

  it('markAllRead délègue au store', () => {
    component.markAllRead();
    expect(markAllRead).toHaveBeenCalled();
  });

  it('openNotification : ferme, marque lu, ne navigue pas sans lien', async () => {
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigateByUrl').and.resolveTo(true);
    component.toggle();
    await component.openNotification(notif({ id: 1, link: null }));
    expect(component.open()).toBeFalse();
    expect(markRead).toHaveBeenCalledWith(1);
    expect(nav).not.toHaveBeenCalled();
  });

  it('openNotification : navigue sur lien interne (localisé)', async () => {
    const router = TestBed.inject(Router);
    const navByUrl = spyOn(router, 'navigateByUrl').and.resolveTo(true);
    await component.openNotification(notif({ id: 2, link: '/forum/mon-sujet#c7' }));
    expect(markRead).toHaveBeenCalledWith(2);
    // Fragment analysé (et non encodé dans le slug) : `/fr/forum/mon-sujet%23c7` serait un 404.
    expect(navByUrl).toHaveBeenCalledOnceWith('/fr/forum/mon-sujet#c7');
  });

  it('trackById renvoie l\'id', () => {
    expect(component.trackById(0, notif({ id: 9 }))).toBe(9);
  });

  it('clic extérieur ferme', () => {
    component.toggle();
    const outside = document.createElement('div');
    document.body.appendChild(outside);
    component.onDocumentClick({ target: outside } as unknown as MouseEvent);
    expect(component.open()).toBeFalse();
    outside.remove();
  });

  it('Escape ferme quand ouvert', () => {
    component.toggle();
    component.onEscape();
    expect(component.open()).toBeFalse();
  });
});
