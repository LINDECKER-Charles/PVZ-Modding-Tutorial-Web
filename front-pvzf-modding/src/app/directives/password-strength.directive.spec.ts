import { TestBed } from '@angular/core/testing';
import { FormControl } from '@angular/forms';

import { PasswordStrengthDirective } from './password-strength.directive';
import { ValidationService } from '../services/utils/validation.service';

describe('PasswordStrengthDirective', () => {
  let directive: PasswordStrengthDirective;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [PasswordStrengthDirective, ValidationService],
    });
    directive = TestBed.inject(PasswordStrengthDirective);
  });

  it('valeur vide -> null (laisse a required)', () => {
    expect(directive.validate(new FormControl(''))).toBeNull();
  });

  it('mot de passe faible -> { passwordStrength: true }', () => {
    expect(directive.validate(new FormControl('weak'))).toEqual({ passwordStrength: true });
  });

  it('mot de passe conforme (12+, maj/min/chiffre/special) -> null', () => {
    expect(directive.validate(new FormControl('Abcdef123!@#x'))).toBeNull();
  });

  it('manque un critere (pas de special) -> invalide', () => {
    expect(directive.validate(new FormControl('Abcdefgh1234'))).toEqual({ passwordStrength: true });
  });
});
