import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

/**
 * Coquille du segment `/:lang`. Sert uniquement de point d'ancrage pour le
 * guard de langue et les routes enfants ; ne rend qu'un `<router-outlet/>`.
 */
@Component({
  selector: 'app-lang-shell',
  standalone: true,
  imports: [RouterOutlet],
  template: '<router-outlet />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LangShellComponent {}
