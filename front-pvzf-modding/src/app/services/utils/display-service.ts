import { Injectable } from '@angular/core';

@Injectable({
  providedIn: 'root',
})
export class DisplayService {

  public formatTempsRestant(date: Date | undefined): string {

    if (!date) return '';

    const diffMs = date.getTime() - Date.now();

    if (diffMs <= 0) return '0s';

    const totalSeconds = Math.floor(diffMs / 1000);

    const h = Math.floor(totalSeconds / 3600);
    const m = Math.floor((totalSeconds % 3600) / 60);
    const s = totalSeconds % 60;

    if (h > 0) return `${h}h ${m}m ${s}s`;
    if (m > 0) return `${m}m ${s}s`;
    return `${s}s`;
  }

}
