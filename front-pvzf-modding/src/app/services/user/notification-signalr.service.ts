import { Injectable, inject, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import * as signalR from '@microsoft/signalr';
import { environment } from '../../../environments/environment';
import { Router } from '@angular/router';
import { ToastService } from '../toaster/toast.service';

@Injectable({
  providedIn: 'root'
})
export class NotificationSignalRService {

  private connection: signalR.HubConnection | null = null;

  private platformId = inject(PLATFORM_ID);
  private toast = inject(ToastService);

  public async startConnection(): Promise<void> {
    if (!isPlatformBrowser(this.platformId)) return;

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
      console.log('SignalR connecté');
      this.toast.info('Connexion réussie', 5000, null);
    } catch (err) {
      console.error('SignalR erreur', err);
    }
  }

  public async stopConnection(): Promise<void> {
    if (!isPlatformBrowser(this.platformId)) return;
    if (!this.connection) return;

    try {
      if (
        this.connection.state !== signalR.HubConnectionState.Disconnected
      ) {
        await this.connection.stop();
      }

      console.log('SignalR déconnecté');
    } catch (err) {
      console.error('Erreur fermeture SignalR', err);
    } finally {
      this.connection = null;
    }
  }

  private registerEvents(): void {
    if (!this.connection) return;

    this.connection.on('notification_received', (notif) => {
      this.toast.info(
        notif.message,
        50000,
        notif.link ?? null
      );
    });
  }
}
