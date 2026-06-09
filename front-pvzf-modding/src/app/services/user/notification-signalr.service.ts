import { Injectable, inject, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import * as signalR from '@microsoft/signalr';
import { environment } from '../../../environments/environment';
import { TranslateService } from '@ngx-translate/core';
import { ToastService } from '../toaster/toast.service';
import { NotificationStoreService } from './notification-store.service';
import { MessagingStoreService } from './messaging-store.service';
import {
  NotificationDto,
  notificationTypeKey,
  parseMetadata,
} from '../../models/user/notification.model';
import {
  IncomingMessagePayload,
  PresenceChangedPayload,
} from '../../models/user/message.model';

@Injectable({
  providedIn: 'root'
})
export class NotificationSignalRService {

  private connection: signalR.HubConnection | null = null;

  private platformId = inject(PLATFORM_ID);
  private toast = inject(ToastService);
  private store = inject(NotificationStoreService);
  private messagingStore = inject(MessagingStoreService);
  private translate = inject(TranslateService);

  public async startConnection(): Promise<void> {
    if (!isPlatformBrowser(this.platformId)) return;

    // Amorce l'état (compteur + aperçu) dès la connexion, indépendamment du transport.
    void this.store.load();
    // Amorce le compteur de messages non lus + l'id utilisateur (badge messagerie).
    void this.messagingStore.load();

    if (
      this.connection &&
      this.connection.state !== signalR.HubConnectionState.Disconnected
    ) {
      return;
    }

    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(`${environment.apiUrl}/api/hubs/notification`, {
        withCredentials: true
      })
      .withAutomaticReconnect()
      .build();

    this.registerEvents();

    try {
      await this.connection.start();
    } catch (err) {
      console.error('SignalR erreur', err);
    }
  }

  public async stopConnection(): Promise<void> {
    if (!isPlatformBrowser(this.platformId)) return;
    this.store.reset();
    this.messagingStore.reset();
    if (!this.connection) return;

    try {
      if (
        this.connection.state !== signalR.HubConnectionState.Disconnected
      ) {
        await this.connection.stop();
      }
    } catch (err) {
      console.error('Erreur fermeture SignalR', err);
    } finally {
      this.connection = null;
    }
  }

  private registerEvents(): void {
    if (!this.connection) return;

    this.connection.on('notification_received', (notif: NotificationDto) => {
      // Source de vérité : le store (liste + compteur). Le toast reste un feedback immédiat.
      this.store.pushIncoming(notif);
      this.toast.info(this.resolveText(notif), 8000, notif.link ?? null);
    });

    // Messagerie privée : même connexion partagée, store dédié.
    this.connection.on('message_received', (payload: IncomingMessagePayload) => {
      this.messagingStore.pushIncoming(payload);
    });

    // Présence live : un interlocuteur passe en ligne / hors-ligne (+ dernier vu).
    this.connection.on('presence_changed', (payload: PresenceChangedPayload) => {
      this.messagingStore.applyPresence(payload);
    });

    // Après une reconnexion, l'état a pu diverger (events ratés) : resynchronise.
    this.connection.onreconnected(() => {
      void this.store.load();
      void this.messagingStore.load();
    });
  }

  /**
   * Texte traduit pour le toast : clé `notifications.types.<type>` interpolée avec
   * les paramètres parsés. Repli sur le `message` backend si le type est inconnu
   * (la clé manquante renvoie la clé elle-même via ngx-translate).
   */
  private resolveText(notif: NotificationDto): string {
    const key = notificationTypeKey(notif.type);
    const translated = this.translate.instant(key, parseMetadata(notif.metadataJson));
    return translated === key ? notif.message : translated;
  }
}
