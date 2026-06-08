import {ChangeDetectionStrategy, Component, Input} from '@angular/core';
import {CommonModule} from '@angular/common';

export type AdminKpiIcon = 'users' | 'verified' | 'banned' | 'admin' | 'chart';

@Component({
  selector: 'app-admin-kpi-card',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './admin-kpi-card.html',
  styleUrl: './admin-kpi-card.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminKpiCard {
  @Input({required: true}) public title = '';
  @Input({required: true}) public value = '';
  @Input() public hint = '';
  @Input() public icon: AdminKpiIcon = 'chart';
  @Input() public accent: 'violet' | 'emerald' | 'amber' | 'rose' = 'violet';
}
