import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from "@angular/router";
import { siteConfig } from '../../../site.config';

@Component({
  selector: 'app-footer',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './footer.component.html',
  styleUrl: './footer.component.css',
})
export class FooterComponent {
  public currentYear = new Date().getFullYear();

  @Input() title: string = siteConfig.name;
  @Input() describe: string =
    'Community tutorials for modding Plants vs. Zombies: Fusion with BepInEx, CustomizeLib and C#.';
}
