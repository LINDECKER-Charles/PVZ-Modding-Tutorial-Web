import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  ElementRef,
  EventEmitter,
  Input,
  Output,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject } from 'rxjs';
import { debounceTime, distinctUntilChanged, switchMap } from 'rxjs/operators';
import { TranslateModule } from '@ngx-translate/core';

import { ModuleService } from '../../../services/request/tutorial/module.service';
import { ModuleTranslationCandidate } from '../../../models/tutorial/tutorial.model';
import { NATIVE_NAMES } from '../../../models/i18n/i18n.model';

const SEARCH_MIN = 2;

/**
 * Sélecteur (modal) du module source d'une traduction par copie liée.
 *
 * Recherche par titre (debounce 300 ms, dernière requête gagnante) parmi les modules
 * candidats à la `targetLanguage` (hors langues déjà prises dans le groupe, côté serveur).
 * Le parent contrôle la visibilité via `[open]` ; émet `selected(candidate)` ou `cancel`.
 * Accessible : role=dialog, aria-modal, focus piégé léger, fermeture Échap. Aucun émoji.
 */
@Component({
  selector: 'app-translation-source-modal',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './translation-source-modal.html',
  styleUrl: './translation-source-modal.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TranslationSourceModalComponent {

  private readonly moduleService = inject(ModuleService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly destroyRef = inject(DestroyRef);

  private readonly _open = signal(false);
  @Input()
  set open(value: boolean) {
    this._open.set(value);
    if (value) {
      this.reset();
      // Focus au champ de recherche une fois le dialog rendu.
      queueMicrotask(() => this.searchRef()?.nativeElement.focus());
    }
  }
  protected readonly isOpen = this._open;

  /** Langue cible de la traduction (filtre serveur + libellé natif affiché). */
  @Input({ required: true }) targetLanguage = '';

  @Output() readonly selected = new EventEmitter<ModuleTranslationCandidate>();
  @Output() readonly dismissed = new EventEmitter<void>();

  protected readonly term = signal('');
  protected readonly results = signal<ModuleTranslationCandidate[]>([]);
  protected readonly loading = signal(false);
  protected readonly errored = signal(false);
  /** Une recherche valide a abouti (distingue « pas encore cherché » de « zéro résultat »). */
  protected readonly searched = signal(false);

  protected readonly targetLanguageName = computed(() =>
    this.targetLanguage ? (NATIVE_NAMES[this.targetLanguage] ?? this.targetLanguage) : '',
  );

  protected readonly showEmpty = computed(
    () => this.searched() && !this.loading() && !this.errored() && this.results().length === 0,
  );

  private readonly search$ = new Subject<string>();
  private readonly searchRef = viewChild<ElementRef<HTMLInputElement>>('search');
  private readonly dialogRef = viewChild<ElementRef<HTMLElement>>('dialog');

  constructor() {
    this.search$
      .pipe(
        debounceTime(300),
        distinctUntilChanged(),
        switchMap((term) => {
          const trimmed = term.trim();
          if (!this.targetLanguage || trimmed.length < SEARCH_MIN) {
            this.loading.set(false);
            this.searched.set(false);
            return [] as ModuleTranslationCandidate[][];
          }
          this.loading.set(true);
          this.errored.set(false);
          // sourceModuleId facultatif : à la création il n'existe pas encore de source.
          return this.moduleService.searchModulesForTranslation(0, this.targetLanguage, trimmed);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (results) => {
          this.results.set(results);
          this.loading.set(false);
          this.searched.set(true);
          this.cdr.markForCheck();
        },
        error: () => {
          this.results.set([]);
          this.loading.set(false);
          this.errored.set(true);
          this.searched.set(true);
          this.cdr.markForCheck();
        },
      });
  }

  protected nativeName(code: string): string {
    return NATIVE_NAMES[code] ?? code;
  }

  protected onTermInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.term.set(value);
    if (value.trim().length < SEARCH_MIN) {
      this.results.set([]);
      this.searched.set(false);
      this.loading.set(false);
      this.errored.set(false);
      return;
    }
    // Feedback immédiat pendant la fenêtre de debounce (spinner dès la saisie valide).
    this.loading.set(true);
    this.errored.set(false);
    this.search$.next(value);
  }

  protected onSelect(candidate: ModuleTranslationCandidate): void {
    this.selected.emit(candidate);
  }

  protected onCancel(): void {
    this.dismissed.emit();
  }

  protected onBackdrop(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.onCancel();
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.stopPropagation();
      this.onCancel();
      return;
    }
    if (event.key === 'Tab') this.trapFocus(event);
  }

  /** Piège le focus à l'intérieur du dialog (Tab / Shift+Tab cyclique). */
  private trapFocus(event: KeyboardEvent): void {
    const root = this.dialogRef()?.nativeElement;
    if (!root) return;
    const focusables = root.querySelectorAll<HTMLElement>(
      'a[href], button:not([disabled]), input:not([disabled]), [tabindex]:not([tabindex="-1"])',
    );
    if (focusables.length === 0) return;
    const first = focusables[0];
    const last = focusables[focusables.length - 1];
    const active = root.ownerDocument.activeElement as HTMLElement | null;
    if (event.shiftKey && active === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && active === last) {
      event.preventDefault();
      first.focus();
    }
  }

  private reset(): void {
    this.term.set('');
    this.results.set([]);
    this.loading.set(false);
    this.errored.set(false);
    this.searched.set(false);
  }
}
