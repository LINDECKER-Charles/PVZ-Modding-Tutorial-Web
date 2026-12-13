import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { signal, WritableSignal } from '@angular/core';

type StoreMethods = 'markRead' | 'markAllRead' | 'clearAll';

import { NotificationsListComponent } from './notifications-list';
import { NotificationService } from '../../../services/request/user/notification.service';
import { NotificationStoreService } from '../../../services/user/notification-store.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { NotificationDto } from '../../../models/user/notification.model';
import { PagedResult } from '../../../models/interface/paged';

function notif(partial: Partial<NotificationDto> & { id: number }): NotificationDto {
  return {
    type: 'topic_comment',
    message: 'fallback',
    link: null,
    metadataJson: null,
    isRead: false,
    createdAt: new Date().toISOString(),
    ...partial,
  };
}

describe('NotificationsListComponent', () => {
  let fixture: ComponentFixture<NotificationsListComponent>;
  let component: NotificationsListComponent;
  let service: jasmine.SpyObj<NotificationService>;
  let store: jasmine.SpyObj<Pick<NotificationStoreService, StoreMethods>> & {
    unreadCount: WritableSignal<number>;
  };

  const page = (items: NotificationDto[], total = items.length): PagedResult<NotificationDto> =>
    ({ items, total, limit: 20, offset: 0 });

  async function setup(items: NotificationDto[], total = items.length): Promise<void> {
    service.list.and.returnValue(of(page(items, total)));

    fixture = TestBed.createComponent(NotificationsListComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(async () => {
    service = jasmine.createSpyObj<NotificationService>('NotificationService', ['list']);

    const unreadCount = signal(0);
    store = jasmine.createSpyObj<Pick<NotificationStoreService, StoreMethods>>(
      'NotificationStoreService',
      ['markRead', 'markAllRead', 'clearAll'],
    ) as jasmine.SpyObj<Pick<NotificationStoreService, StoreMethods>> & {
      unreadCount: WritableSignal<number>;
    };
    store.markRead.and.resolveTo();
    store.markAllRead.and.resolveTo();
    store.clearAll.and.resolveTo();
    store.unreadCount = unreadCount;

    const language = { current: signal('en') } as unknown as LanguageService;
    const toaster = jasmine.createSpyObj<ToastService>('ToastService', ['error']);

    await TestBed.configureTestingModule({
      imports: [NotificationsListComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        { provide: NotificationService, useValue: service },
        { provide: NotificationStoreService, useValue: store },
        { provide: LanguageService, useValue: language },
        { provide: ToastService, useValue: toaster },
      ],
    }).compileComponents();
  });

  it('charge la première page au démarrage', async () => {
    await setup([notif({ id: 1 })]);
    expect(service.list).toHaveBeenCalledWith(20, 0);
    expect(component.items().length).toBe(1);
  });

  it('dérive la famille et l\'icône depuis le type backend', async () => {
    await setup([
      notif({ id: 1, type: 'topic_comment' }),
      notif({ id: 2, type: 'topic_vote' }),
      notif({ id: 3, type: 'new_message' }),
      notif({ id: 4, type: 'content_hidden' }),
    ]);
    const families = component.filtered().map((v) => v.family);
    expect(families).toEqual(['reply', 'reaction', 'message', 'moderation']);
    expect(component.filtered()[0].iconImg).toContain('bubble.png');
    expect(component.filtered()[2].iconEmoji).toBe('✉');
  });

  it('filtre côté client par famille', async () => {
    await setup([
      notif({ id: 1, type: 'topic_comment' }),
      notif({ id: 2, type: 'new_message' }),
    ]);
    component.selectFilter('messages');
    expect(component.filtered().map((v) => v.notif.id)).toEqual([2]);
    component.selectFilter('replies');
    expect(component.filtered().map((v) => v.notif.id)).toEqual([1]);
  });

  it('filtre « unread » ne garde que les non lus', async () => {
    await setup([
      notif({ id: 1, isRead: false }),
      notif({ id: 2, isRead: true }),
    ]);
    component.selectFilter('unread');
    expect(component.filtered().map((v) => v.notif.id)).toEqual([1]);
    expect(component.unreadInPage()).toBe(1);
  });

  it('regroupe par tranche temporelle (today / yesterday / earlier)', async () => {
    // Bornes calendaires (minuit local) plutôt que des offsets en heures :
    // `now - 26h` bascule en « earlier » quand le test tourne avant 2h du matin.
    const startOfToday = new Date();
    startOfToday.setHours(0, 0, 0, 0);
    await setup([
      notif({ id: 1, createdAt: new Date().toISOString() }),
      notif({ id: 2, createdAt: new Date(startOfToday.getTime() - 3600_000).toISOString() }),
      notif({ id: 3, createdAt: new Date(startOfToday.getTime() - 10 * 86_400_000).toISOString() }),
    ]);
    expect(component.groups().map((g) => g.key)).toEqual(['today', 'yesterday', 'earlier']);
  });

  it('marque lu localement + via le store sans naviguer', async () => {
    await setup([notif({ id: 1, isRead: false })]);
    await component.markRead(component.items()[0]);
    expect(store.markRead).toHaveBeenCalledWith(1);
    expect(component.items()[0].isRead).toBeTrue();
  });

  it('ouvre une notification : marque lu puis navigue sur le lien', async () => {
    await setup([notif({ id: 1, isRead: false, link: '/forum/mon-sujet#c4' })]);
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigateByUrl').and.resolveTo(true);
    await component.open(component.items()[0]);
    expect(store.markRead).toHaveBeenCalledWith(1);
    expect(nav).toHaveBeenCalledOnceWith(jasmine.stringMatching(/^\/[a-z]{2}\/forum\/mon-sujet#c4$/));
  });

  it('ligne non interactive : le texte est le bouton d ouverture, aucun contrôle imbriqué', async () => {
    await setup([notif({ id: 1, isRead: false, link: '/topics/5' })]);
    spyOn(TestBed.inject(Router), 'navigateByUrl').and.resolveTo(true);
    const host = fixture.nativeElement as HTMLElement;
    const row = host.querySelector('.notif-row')!;
    expect(row.getAttribute('role')).toBeNull();
    expect(row.hasAttribute('tabindex')).toBeFalse();
    expect(host.querySelectorAll('[role="button"] button, button button').length).toBe(0);

    const openButton = row.querySelector<HTMLButtonElement>('button.n-open')!;
    expect(openButton.textContent?.trim()).not.toBe('');
    openButton.click();
    await fixture.whenStable();
    expect(store.markRead).toHaveBeenCalledWith(1);
  });

  it('masque la suppression unitaire tant que l\'endpoint est absent', async () => {
    await setup([notif({ id: 1 })]);
    expect(component.showDelete).toBeFalse();
    await component.deleteOne(component.items()[0]);
    expect(component.items().length).toBe(1);
  });

  it('marque tout lu via le store', async () => {
    await setup([notif({ id: 1, isRead: false }), notif({ id: 2, isRead: false })]);
    await component.markAllRead();
    expect(store.markAllRead).toHaveBeenCalled();
    expect(component.items().every((n) => n.isRead)).toBeTrue();
  });

  it('clearAll : confirme, vide la vue et appelle le store', async () => {
    await setup([notif({ id: 1 })]);
    spyOn(window, 'confirm').and.returnValue(true);
    await component.clearAll();
    expect(store.clearAll).toHaveBeenCalled();
    expect(component.items().length).toBe(0);
    expect(component.total()).toBe(0);
  });

  it('clearAll annulé : ne mute rien', async () => {
    await setup([notif({ id: 1 })]);
    spyOn(window, 'confirm').and.returnValue(false);
    await component.clearAll();
    expect(store.clearAll).not.toHaveBeenCalled();
    expect(component.items().length).toBe(1);
  });

  it('pagination : recharge avec le bon offset', async () => {
    await setup(Array.from({ length: 20 }, (_, i) => notif({ id: i + 1 })), 45);
    expect(component.pageCount()).toBe(3);
    service.list.calls.reset();
    service.list.and.returnValue(of(page([notif({ id: 99 })], 45)));
    await component.goToPage(2);
    expect(service.list).toHaveBeenCalledWith(20, 20);
    expect(component.currentPage()).toBe(2);
  });

  it('état vide global vs vide filtré', async () => {
    await setup([notif({ id: 1, type: 'topic_comment' })]);
    expect(component.isEmptyGlobal()).toBeFalse();
    component.selectFilter('messages');
    expect(component.isEmptyFiltered()).toBeTrue();
  });

  it('gère l\'erreur de chargement', async () => {
    service.list.and.returnValue(throwError(() => new Error('boom')));
    fixture = TestBed.createComponent(NotificationsListComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    expect(component.hasError()).toBeTrue();
  });
});
