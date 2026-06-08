import { ChangeDetectionStrategy, Component } from '@angular/core';
import {RouterOutlet} from '@angular/router';
import {AdminNav} from '../admin-nav/admin-nav';

@Component({
  selector: 'app-admin-layout',
  imports: [
    RouterOutlet,
    AdminNav
  ],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminLayout {

}
