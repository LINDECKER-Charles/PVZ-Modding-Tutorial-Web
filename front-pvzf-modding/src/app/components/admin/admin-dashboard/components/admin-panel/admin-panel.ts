import {Component, Input} from '@angular/core';

@Component({
  selector: 'app-admin-panel',
  templateUrl: './admin-panel.html',
  styleUrl: './admin-panel.css',
})
export class AdminPanel {
  @Input({required: true}) public title = '';
  @Input() public subtitle = '';
}
