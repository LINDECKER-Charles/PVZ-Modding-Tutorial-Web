import { computed, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { firstValueFrom } from 'rxjs';

import { NotificationDto } from '../../models/user/notification.model';
import { NotificationService } from '../request/user/notification.service';

/**
 * Magasin signal-first des notifications de l'utilisateur courant.
 *
 * Source de vérité unique pour la cloche du header et la page `/notifications` :
 * détient la liste récente, le compteur de non-lus, et applique les mutations
 * (lecture, push temps réel) de façon optimiste.
 *
 * Le service est alimenté par `NotificationSignalRService` via `pushIncoming(...)`
 * (le service SignalR injecte le store, pas l'inverse : aucune dépendance circulaire).
 * SSR-safe : aucun appel réseau hors navigateur.
 */
@Injectable({
  providedIn: 'root',
})
export class NotificationStoreService {

  /** Nombre d'items conservés dans le dropdown du header (la page utilise sa propre pagination). */
  public static readonly PREVIEW_SIZE = 10;

  private readonly rest = inject(NotificationService);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  private readonly itemsState = signal<NotificationDto[]>([]);
  private readonly unreadState = signal<number>(0);

  /** Dernières notifications connues (les plus récentes en tête). */
  public readonly items = this.itemsState.asReadonly();
  /** Compteur de notifications non lues. */
  public readonly unreadCount = this.unreadState.asReadonly();
  /** Aperçu borné pour le dropdown de la cloche. */
  public readonly preview = computed(() =>
    this.itemsState().slice(0, NotificationStoreService.PREVIEW_SIZE)
  );

  /**
   * Amorçage au login / démarrage navigateur : compteur de non-lus + aperçu.
   * Idempotent et tolérant aux erreurs réseau (la cloche reste fonctionnelle à 0).
   */
  public async load(): Promise<void> {
    if (!this.isBrowser) return;

    try {
      const [unread, page] = await Promise.all([
        firstValueFrom(this.rest.unreadCount()),
        firstValueFrom(this.rest.list(NotificationStoreService.PREVIEW_SIZE, 0)),
      ]);
      this.unreadState.set(unread.count);
      this.itemsState.set(page.items);
    } catch (error) {
      console.error('Notifications : chargement initial échoué', error);
    }
  }

  /** Recharge uniquement le compteur de non-lus (léger, ex. reconnexion SignalR). */
  public async refreshUnreadCount(): Promise<void> {
    if (!this.isBrowser) return;
    try {
      const { count } = await firstValueFrom(this.rest.unreadCount());
      this.unreadState.set(count);
    } catch (error) {
      console.error('Notifications : refresh compteur échoué', error);
    }
  }

  /**
   * Réception temps réel (appelé par `NotificationSignalRService`) :
   * préfixe la liste et incrémente le compteur. Dédoublonne par id (ack/reconnexion).
   */
  public pushIncoming(notif: NotificationDto): void {
    let added = false;
    this.itemsState.update((items) => {
      if (items.some((n) => n.id === notif.id)) return items;
      added = true;
      return [notif, ...items];
    });
    if (added && !notif.isRead) {
      this.unreadState.update((c) => c + 1);
    }
  }

  /**
   * Marque une notification comme lue (optimiste, puis persiste).
   * No-op si déjà lue ou inconnue du store.
   */
  public async markRead(id: number): Promise<void> {
    const target = this.itemsState().find((n) => n.id === id);
    if (target && target.isRead) return;

    this.itemsState.update((items) =>
      items.map((n) => (n.id === id ? { ...n, isRead: true } : n))
    );
    this.unreadState.update((c) => Math.max(0, c - 1));

    if (!this.isBrowser) return;
    try {
      await firstValueFrom(this.rest.markRead(id));
    } catch (error) {
      console.error('Notifications : markRead échoué', error);
      // Resynchronise le compteur depuis la source de vérité en cas d'échec.
      void this.refreshUnreadCount();
    }
  }

  /** Marque toutes les notifications connues comme lues (optimiste, puis persiste). */
  public async markAllRead(): Promise<void> {
    if (this.unreadState() === 0) return;

    this.itemsState.update((items) => items.map((n) => ({ ...n, isRead: true })));
    this.unreadState.set(0);

    if (!this.isBrowser) return;
    try {
      await firstValueFrom(this.rest.markAllRead());
    } catch (error) {
      console.error('Notifications : markAllRead échoué', error);
      void this.refreshUnreadCount();
    }
  }

  /** Supprime toutes les notifications (optimiste, puis persiste). */
  public async clearAll(): Promise<void> {
    if (this.itemsState().length === 0 && this.unreadState() === 0) return;

    this.itemsState.set([]);
    this.unreadState.set(0);

    if (!this.isBrowser) return;
    try {
      await firstValueFrom(this.rest.clearAll());
    } catch (error) {
      console.error('Notifications : clearAll échoué', error);
      // Resynchronise depuis la source de vérité (la purge serveur a pu échouer).
      void this.load();
    }
  }

  /** Réinitialise l'état (déconnexion). */
  public reset(): void {
    this.itemsState.set([]);
    this.unreadState.set(0);
  }
}
