import { Injectable } from '@angular/core';
import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

export interface PasswordRequirement {
  /** Suffixe de clé i18n (le libellé est rendu par les composants via `…passwordReq.<key>` / `…req.<key>`). */
  key: string;
  met: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class ValidationService {

  /**
   * Politique alignée sur la recommandation CNIL (délibération 2022-100, cas 1)
   * et sur PasswordPolicy côté back : 12 caractères minimum avec majuscule,
   * minuscule, chiffre et caractère spécial.
   */
  public static readonly PASSWORD_MIN_LENGTH = 12;

  constructor() { }

  public passwordRequirements(password: string): PasswordRequirement[] {
    const value = password ?? '';
    return [
      { key: 'length', met: value.length >= ValidationService.PASSWORD_MIN_LENGTH },
      { key: 'uppercase', met: /[A-Z]/.test(value) },
      { key: 'lowercase', met: /[a-z]/.test(value) },
      { key: 'digit', met: /\d/.test(value) },
      { key: 'special', met: /[^A-Za-z0-9]/.test(value) },
    ];
  }

  public validPassword(password: string): boolean {
    return this.passwordRequirements(password).every(requirement => requirement.met);
  }

  /**
   * Validator Angular réutilisable (point de vérité unique) pour la force du
   * mot de passe. S'appuie sur {@link validPassword} : pas de duplication de la
   * règle dans les composants. À brancher sur le `FormControl`/`ngModel` du
   * champ password — la validité du formulaire reflète alors la politique sans
   * re-check manuel au submit.
   *
   * Un champ vide est laissé à `Validators.required` (renvoie `null`).
   */
  public passwordStrengthValidator(): ValidatorFn {
    return (control: AbstractControl): ValidationErrors | null => {
      const value = control.value as string;
      if (!value) {
        return null;
      }
      return this.validPassword(value) ? null : { passwordStrength: true };
    };
  }

  public validEmail(email: string): boolean{
    const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;
    return emailRegex.test(email);
  }

  public validSlug(slug: string): boolean {
    if (!slug) return false;
    if (slug.length < 3 || slug.length > 30) return false;
    if (slug.includes('--')) return false;
    const slugRegex = /^[a-z0-9](?:[a-z0-9-]{1,28}[a-z0-9])?$/;
    return slugRegex.test(slug);
  }

}
