import { Directive, inject } from '@angular/core';
import { AbstractControl, NG_VALIDATORS, ValidationErrors, Validator } from '@angular/forms';

import { ValidationService } from '../services/utils/validation.service';

/**
 * Branche {@link ValidationService.passwordStrengthValidator} sur un control
 * template-driven (`ngModel`). Point de vérité unique de la politique mot de
 * passe : la validité du formulaire suffit, plus de re-check manuel au submit.
 *
 * Usage : `<app-password-input appPasswordStrength [(ngModel)]="password">`.
 * L'erreur `passwordStrength` se trouve alors sur le control.
 */
@Directive({
  selector: '[appPasswordStrength][ngModel]',
  standalone: true,
  providers: [
    { provide: NG_VALIDATORS, useExisting: PasswordStrengthDirective, multi: true },
  ],
})
export class PasswordStrengthDirective implements Validator {
  private readonly validation = inject(ValidationService);
  private readonly fn = this.validation.passwordStrengthValidator();

  public validate(control: AbstractControl): ValidationErrors | null {
    return this.fn(control);
  }
}
