import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { catchError, EMPTY } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { ContactService } from '../../../services/request/support/contact.service';
import { AuthService } from '../../../services/request/auth.service';
import { FormState } from '../../../services/forms/form-state';
import { FormActionComponent } from '../../shared/form-action/form-action.component';
import { ContactRequestType } from '../../../models/support/contact.model';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

const SUBJECT_MIN = 3;
const SUBJECT_MAX = 150;
const MESSAGE_MIN = 10;
const MESSAGE_MAX = 4000;

/**
 * Page publique `/:lang/contact` (feature 21) : signalement de problème ou feedback.
 * Signal-first / OnPush / zoneless. Email pré-rempli si connecté (tant que le champ
 * n'a pas été édité). Honeypot : champ leurre masqué ; s'il est rempli (bot), la
 * soumission est court-circuitée en faux succès sans appel réseau.
 */
@Component({
  selector: 'app-contact',
  standalone: true,
  imports: [CommonModule, FormsModule, TranslateModule, FormActionComponent, PvzfSpriteComponent],
  templateUrl: './contact.component.html',
  styleUrl: './contact.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class ContactComponent {
  protected readonly state = inject(FormState);
  private readonly contactService = inject(ContactService);
  private readonly auth = inject(AuthService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public readonly type = signal<ContactRequestType>('problem');
  public readonly email = signal('');
  public readonly subject = signal('');
  public readonly message = signal('');
  /** Champ leurre (honeypot) : doit rester vide pour un humain. */
  public readonly website = signal('');

  /** Affichage des erreurs de validation après la 1re tentative d'envoi. */
  public readonly submitAttempted = signal(false);

  public readonly subjectMax = SUBJECT_MAX;
  public readonly messageMax = MESSAGE_MAX;

  /** L'email pré-rempli est figé dès que l'utilisateur édite le champ. */
  private readonly emailEdited = signal(false);

  public readonly emailInvalid = computed(() => {
    const value = this.email().trim();
    return value.length === 0 || value.length > 255 || !EMAIL_PATTERN.test(value);
  });

  public readonly subjectInvalid = computed(() => {
    const length = this.subject().trim().length;
    return length < SUBJECT_MIN || length > SUBJECT_MAX;
  });

  public readonly messageInvalid = computed(() => {
    const length = this.message().trim().length;
    return length < MESSAGE_MIN || length > MESSAGE_MAX;
  });

  public readonly formInvalid = computed(
    () => this.emailInvalid() || this.subjectInvalid() || this.messageInvalid(),
  );

  constructor() {
    effect(() => {
      const user = this.auth.userSignal();
      if (user?.email && !this.emailEdited() && this.email() === '') {
        this.email.set(user.email);
      }
    });
  }

  public onEmailInput(value: string): void {
    this.emailEdited.set(true);
    this.email.set(value);
  }

  public onSubmit(): void {
    this.submitAttempted.set(true);
    if (this.formInvalid() || this.state.loading()) return;

    // Honeypot rempli = bot : faux succès local, aucun appel réseau.
    if (this.website().trim().length > 0) {
      this.state.success.set(this.translate.instant('contact.successMessage'));
      return;
    }

    this.state
      .run(
        this.contactService.submit({
          type: this.type(),
          email: this.email().trim(),
          subject: this.subject().trim(),
          message: this.message().trim(),
          website: '',
        }),
        {
          successMessage: this.translate.instant('contact.successMessage'),
          mapError: (err: unknown) => {
            const status = (err as { status?: number })?.status;
            return this.translate.instant(
              status === 429 ? 'contact.errorRateLimited' : 'contact.errorGeneric',
            );
          },
        },
      )
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }

  /** Réinitialise le formulaire après un succès (« envoyer une autre demande »). */
  public resetForm(): void {
    this.state.reset();
    this.submitAttempted.set(false);
    this.subject.set('');
    this.message.set('');
    this.website.set('');
  }
}
