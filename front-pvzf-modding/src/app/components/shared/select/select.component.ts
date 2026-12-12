import {
  ChangeDetectionStrategy,
  Component,
  DoCheck,
  ElementRef,
  Injector,
  afterNextRender,
  afterRenderEffect,
  computed,
  inject,
  input,
  model,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { DOCUMENT, NgTemplateOutlet } from '@angular/common';
import { ControlValueAccessor, NgControl, Validators } from '@angular/forms';
import { _IdGenerator } from '@angular/cdk/a11y';
import { CdkConnectedOverlay, ConnectedPosition, ConnectedOverlayPositionChange } from '@angular/cdk/overlay';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { TranslateOrPipe } from '../../../pipes/translate-or.pipe';

import { IconComponent } from '../icon/icon.component';
import { PvzfSpriteComponent } from '../pvzf-sprite/pvzf-sprite';
import {
  FlatOption,
  SelectAppearance,
  SelectItem,
  SelectOption,
  buildSelectModel,
  filterSections,
  firstEnabled,
  lastEnabled,
  moveActive,
  typeaheadMatch,
} from './select.model';

type OpenSource = 'keyboard' | 'pointer' | 'touch';
type InitialActive = 'selected' | 'first' | 'last';

/** Délai (ms) au-delà duquel la saisie rapide repart de zéro (APG). */
const TYPEAHEAD_RESET_MS = 500;
const PAGE_STEP = 10;
const OFFSET = 6;

const BELOW_START: ConnectedPosition = { originX: 'start', originY: 'bottom', overlayX: 'start', overlayY: 'top', offsetY: OFFSET };
const ABOVE_START: ConnectedPosition = { originX: 'start', originY: 'top', overlayX: 'start', overlayY: 'bottom', offsetY: -OFFSET };
const BELOW_END: ConnectedPosition = { originX: 'end', originY: 'bottom', overlayX: 'end', overlayY: 'top', offsetY: OFFSET };
const ABOVE_END: ConnectedPosition = { originX: 'end', originY: 'top', overlayX: 'end', overlayY: 'bottom', offsetY: -OFFSET };

/**
 * Liste déroulante PvZ (« select-only combobox » WAI-ARIA APG), en remplacement
 * du `<select>` natif dont le panneau ouvert n'est pas stylable.
 *
 * - Déclencheur `<button role="combobox">` (labellisable par `<label for>`).
 * - Panneau en overlay CDK (bascule au-dessus près du bas de l'écran, suit le
 *   scroll) contenant un `listbox` ; focus visuel via `aria-activedescendant`.
 * - Clavier APG complet, saisie rapide, filtre optionnel (`searchable`).
 * - Double API : `ControlValueAccessor` (formControlName / formControl / ngModel)
 *   et `[(value)]` (model signal) ; `(selectionChange)` ne relaie que les choix de
 *   l'utilisateur. Les états invalid/touched/required du contrôle de formulaire
 *   sont reflétés visuellement et en ARIA.
 *
 * Le panneau étant rendu hors de l'hôte (overlay), son thème repose uniquement
 * sur les jetons sémantiques hérités de `html.dark`.
 */
@Component({
  selector: 'app-select',
  standalone: true,
  imports: [CdkConnectedOverlay, NgTemplateOutlet, TranslateModule, TranslateOrPipe, IconComponent, PvzfSpriteComponent],
  templateUrl: './select.component.html',
  styleUrl: './select.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[attr.data-appearance]': 'appearance()',
    '[class.is-open]': 'isOpen()',
    '[class.is-disabled]': 'isDisabled()',
    '[class.is-invalid]': 'isInvalid()',
  },
})
export class SelectComponent<T> implements ControlValueAccessor, DoCheck {
  // ===== API =====
  public readonly options = input<readonly SelectItem<T>[]>([]);
  /** Valeur sélectionnée — `[(value)]`. Comparée aux options via `compareWith`. */
  public readonly value = model<T | null>(null);
  /** Texte affiché quand aucune option ne correspond à la valeur. */
  public readonly placeholder = input<string | undefined>(undefined);
  public readonly appearance = input<SelectAppearance>('field');
  /** Affiche un champ de filtre en tête du panneau (longues listes, langues). */
  public readonly searchable = input(false);
  public readonly disabled = input(false);
  public readonly invalid = input(false);
  public readonly required = input(false);
  /** Id posé sur le déclencheur (cible d'un `<label for>`). */
  public readonly inputId = input<string | undefined>(undefined);
  public readonly ariaLabel = input<string | undefined>(undefined);
  public readonly ariaLabelledby = input<string | undefined>(undefined);
  public readonly ariaDescribedby = input<string | undefined>(undefined);
  public readonly compareWith = input<(a: T | null, b: T | null) => boolean>(Object.is);
  /** Bord du déclencheur sur lequel le panneau s'aligne en priorité. */
  public readonly panelAlign = input<'start' | 'end'>('start');
  /** Choix de l'utilisateur uniquement (jamais émis par `writeValue`). */
  public readonly selectionChange = output<T>();

  // ===== Dépendances =====
  private readonly translate = inject(TranslateService);
  private readonly document = inject(DOCUMENT);
  private readonly injector = inject(Injector);
  private readonly ngControl = inject(NgControl, { self: true, optional: true });

  // ===== État =====
  protected readonly isOpen = signal(false);
  protected readonly query = signal('');
  /** Index stable (liste complète) de l'option active, -1 si aucune. */
  protected readonly activeIndex = signal(-1);
  protected readonly panelAbove = signal(false);
  protected readonly triggerWidth = signal(0);
  protected readonly filterFocused = signal(false);
  private readonly cvaDisabled = signal(false);
  private readonly controlInvalid = signal(false);
  private readonly controlRequired = signal(false);

  private lastPointerType = '';
  private typeBuffer = '';
  private typedAt = 0;
  private onChange: (value: T | null) => void = () => {};
  private onTouched: () => void = () => {};

  // ===== Ids =====
  private readonly baseId = inject(_IdGenerator).getId('app-select-');
  protected readonly listboxId = `${this.baseId}-listbox`;
  protected readonly triggerId = computed(() => this.inputId() ?? `${this.baseId}-trigger`);

  // ===== Dérivés =====
  protected readonly selectModel = computed(() => buildSelectModel(this.options()));
  protected readonly selected = computed<FlatOption<T> | null>(() => {
    const compare = this.compareWith();
    const value = this.value();
    return this.selectModel().flat.find((entry) => compare(entry.option.value, value)) ?? null;
  });
  protected readonly selectedIndex = computed(() => this.selected()?.index ?? -1);
  protected readonly visibleSections = computed(() =>
    filterSections(this.selectModel().sections, this.query(), (option) => this.labelOf(option)),
  );
  protected readonly visibleOptions = computed(() => this.visibleSections().flatMap((s) => s.options));
  protected readonly activeDescendant = computed(() => {
    const index = this.activeIndex();
    return this.isOpen() && this.visibleOptions().some((entry) => entry.index === index)
      ? this.optionId(index)
      : null;
  });
  protected readonly isDisabled = computed(() => this.disabled() || this.cvaDisabled());
  protected readonly isInvalid = computed(() => this.invalid() || this.controlInvalid());
  protected readonly isRequired = computed(() => this.required() || this.controlRequired());
  protected readonly positions = computed<ConnectedPosition[]>(() =>
    this.panelAlign() === 'end'
      ? [BELOW_END, ABOVE_END, BELOW_START, ABOVE_START]
      : [BELOW_START, ABOVE_START, BELOW_END, ABOVE_END],
  );

  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');
  private readonly filterInput = viewChild<ElementRef<HTMLInputElement>>('filter');
  private readonly listbox = viewChild<ElementRef<HTMLElement>>('listbox');

  constructor() {
    if (this.ngControl) this.ngControl.valueAccessor = this;

    // Garde l'option active visible dans la zone défilante du listbox.
    afterRenderEffect(() => {
      const index = this.activeIndex();
      const list = this.listbox()?.nativeElement;
      if (!this.isOpen() || !list || index < 0) return;
      const option = list.querySelector<HTMLElement>(`[id="${this.optionId(index)}"]`);
      if (option) scrollIntoList(list, option);
    });
  }

  protected optionId(index: number): string {
    return `${this.baseId}-opt-${index}`;
  }

  protected groupId(key: number): string {
    return `${this.baseId}-group-${key}`;
  }

  protected labelOf(option: SelectOption<T>): string {
    if (!option.labelKey) return option.label ?? '';
    const translated: unknown = this.translate.instant(option.labelKey);
    // ngx-translate renvoie la clé elle-même quand elle manque : repli sur le libellé littéral.
    return translated === option.labelKey && option.label !== undefined ? option.label : String(translated);
  }

  // ===== Ouverture / fermeture =====
  protected open(source: OpenSource, initial: InitialActive = 'selected'): void {
    if (this.isDisabled() || this.isOpen()) return;
    const trigger = this.trigger().nativeElement;
    this.triggerWidth.set(trigger.getBoundingClientRect().width);
    this.query.set('');
    this.activeIndex.set(this.initialActive(initial));
    this.isOpen.set(true);

    if (this.searchable() && source !== 'touch') {
      afterNextRender(() => this.filterInput()?.nativeElement.focus(), { injector: this.injector });
    } else if (this.document.activeElement !== trigger) {
      trigger.focus();
    }
  }

  protected close(restoreFocus: boolean): void {
    if (!this.isOpen()) return;
    this.isOpen.set(false);
    this.query.set('');
    this.typeBuffer = '';
    if (restoreFocus) this.trigger().nativeElement.focus();
    this.markTouched();
  }

  /** Fermeture initiée par l'overlay lui-même (Échap hors du composant, dispose). */
  protected onOverlayDetach(): void {
    if (!this.isOpen()) return;
    const active = this.document.activeElement;
    this.close(!active || active === this.document.body);
  }

  protected onPositionChange(change: ConnectedOverlayPositionChange): void {
    this.panelAbove.set(change.connectionPair.overlayY === 'bottom');
  }

  // ===== Pointeur =====
  protected onTriggerPointerDown(event: PointerEvent): void {
    this.lastPointerType = event.pointerType;
  }

  /**
   * Un clic sur un <label> associé au déclencheur est réémis par le navigateur
   * sur celui-ci : on laisse ce second clic refermer, sinon le panneau se
   * fermerait puis se rouvrirait aussitôt.
   */
  protected onOutsideClick(event: MouseEvent): void {
    const label = (event.target as Element | null)?.closest?.('label');
    if (label?.control === this.trigger().nativeElement) return;
    this.close(false);
  }

  protected onTriggerClick(): void {
    const source: OpenSource = this.lastPointerType === 'touch' ? 'touch' : 'pointer';
    this.lastPointerType = '';
    if (this.isOpen()) this.close(true);
    else this.open(source);
  }

  /** Garde le focus sur le déclencheur / le filtre pendant un clic dans le panneau. */
  protected onPanelMouseDown(event: MouseEvent): void {
    if (event.target !== this.filterInput()?.nativeElement) event.preventDefault();
  }

  protected onOptionPointerMove(entry: FlatOption<T>): void {
    if (!entry.option.disabled && this.activeIndex() !== entry.index) this.activeIndex.set(entry.index);
  }

  protected choose(entry: FlatOption<T>, restoreFocus = true): void {
    if (entry.option.disabled) return;
    this.commit(entry.option.value);
    this.close(restoreFocus);
  }

  protected onTriggerBlur(): void {
    if (!this.isOpen()) this.markTouched();
  }

  // ===== Clavier =====
  protected onTriggerKeydown(event: KeyboardEvent): void {
    if (this.isDisabled()) return;
    if (!this.isOpen()) {
      this.handleClosedKey(event);
      return;
    }
    if (this.handleListKey(event)) return;

    if (event.key === ' ') {
      event.preventDefault();
      if (this.isTyping()) this.typeahead(' ');
      else this.chooseActive();
    } else if (isPrintable(event)) {
      event.preventDefault();
      this.typeahead(event.key);
    }
  }

  /** Espace sur un bouton déclenche un clic au relâchement (Firefox) : neutralisé. */
  protected onTriggerKeyup(event: KeyboardEvent): void {
    if (event.key === ' ') event.preventDefault();
  }

  protected onFilterKeydown(event: KeyboardEvent): void {
    if (event.key === 'Home' || event.key === 'End') return; // curseur du champ
    this.handleListKey(event);
  }

  protected onFilterInput(event: Event): void {
    this.applyQuery((event.target as HTMLInputElement).value);
  }

  /** Filtre la liste et active la première option activable restante. */
  private applyQuery(query: string): void {
    this.query.set(query);
    const visible = this.visibleOptions();
    const first = firstEnabled(disabledFlags(visible));
    this.activeIndex.set(first >= 0 ? visible[first].index : -1);
  }

  private handleClosedKey(event: KeyboardEvent): void {
    switch (event.key) {
      case 'ArrowDown':
      case 'ArrowUp':
      case 'Enter':
      case ' ':
        event.preventDefault();
        this.open('keyboard');
        return;
      case 'Home':
        event.preventDefault();
        this.open('keyboard', 'first');
        return;
      case 'End':
        event.preventDefault();
        this.open('keyboard', 'last');
        return;
      default:
        if (!isPrintable(event)) return;
        event.preventDefault();
        this.open('keyboard');
        if (this.searchable()) this.applyQuery(event.key);
        else this.typeahead(event.key);
    }
  }

  /** Touches communes déclencheur ouvert / filtre. Retourne `true` si traitée. */
  private handleListKey(event: KeyboardEvent): boolean {
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        if (!event.altKey) this.move(1);
        return true;
      case 'ArrowUp':
        event.preventDefault();
        if (event.altKey) this.chooseActive();
        else this.move(-1);
        return true;
      case 'PageDown':
        event.preventDefault();
        this.move(PAGE_STEP);
        return true;
      case 'PageUp':
        event.preventDefault();
        this.move(-PAGE_STEP);
        return true;
      case 'Home':
        event.preventDefault();
        this.moveToEdge('first');
        return true;
      case 'End':
        event.preventDefault();
        this.moveToEdge('last');
        return true;
      case 'Enter':
        event.preventDefault();
        this.chooseActive();
        return true;
      case 'Escape':
        event.preventDefault();
        event.stopPropagation();
        this.close(true);
        return true;
      case 'Tab':
        // Valide l'option active puis laisse le Tab natif partir du déclencheur.
        this.trigger().nativeElement.focus();
        this.commitActive();
        this.close(false);
        return true;
      default:
        return false;
    }
  }

  private chooseActive(): void {
    const entry = this.activeEntry();
    if (entry) this.choose(entry);
    else this.close(true);
  }

  private commitActive(): void {
    const entry = this.activeEntry();
    if (entry && !entry.option.disabled) this.commit(entry.option.value);
  }

  private activeEntry(): FlatOption<T> | undefined {
    const index = this.activeIndex();
    return this.visibleOptions().find((entry) => entry.index === index);
  }

  private move(delta: number): void {
    const visible = this.visibleOptions();
    const position = visible.findIndex((entry) => entry.index === this.activeIndex());
    const next = moveActive(disabledFlags(visible), position, delta);
    if (next >= 0) this.activeIndex.set(visible[next].index);
  }

  private moveToEdge(edge: 'first' | 'last'): void {
    const visible = this.visibleOptions();
    const flags = disabledFlags(visible);
    const position = edge === 'first' ? firstEnabled(flags) : lastEnabled(flags);
    if (position >= 0) this.activeIndex.set(visible[position].index);
  }

  private initialActive(initial: InitialActive): number {
    const flat = this.selectModel().flat;
    const flags = disabledFlags(flat);
    const selected = this.selected();
    if (initial === 'selected' && selected && !selected.option.disabled) return selected.index;
    const position = initial === 'last' ? lastEnabled(flags) : firstEnabled(flags);
    return position >= 0 ? flat[position].index : -1;
  }

  private isTyping(): boolean {
    return this.typeBuffer.length > 0 && Date.now() - this.typedAt <= TYPEAHEAD_RESET_MS;
  }

  private typeahead(char: string): void {
    const now = Date.now();
    this.typeBuffer = now - this.typedAt > TYPEAHEAD_RESET_MS ? char : this.typeBuffer + char;
    this.typedAt = now;

    const visible = this.visibleOptions();
    const position = visible.findIndex((entry) => entry.index === this.activeIndex());
    const labels = visible.map((entry) => this.labelOf(entry.option));
    const hit = typeaheadMatch(labels, disabledFlags(visible), this.typeBuffer, position);
    if (hit >= 0) this.activeIndex.set(visible[hit].index);
  }

  // ===== Valeur / formulaires =====
  private commit(value: T): void {
    if (this.selected() && this.compareWith()(this.value(), value)) return;
    this.value.set(value);
    this.onChange(value);
    this.selectionChange.emit(value);
  }

  private markTouched(): void {
    this.onTouched();
    this.syncControlState();
  }

  private syncControlState(): void {
    const control = this.ngControl;
    if (!control) return;
    this.controlInvalid.set(!!control.invalid && !!control.touched);
    this.controlRequired.set(!!control.control?.hasValidator(Validators.required));
  }

  public ngDoCheck(): void {
    this.syncControlState();
  }

  public writeValue(value: T | null): void {
    this.value.set(value ?? null);
  }

  public registerOnChange(fn: (value: T | null) => void): void {
    this.onChange = fn;
  }

  public registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  public setDisabledState(isDisabled: boolean): void {
    this.cvaDisabled.set(isDisabled);
    if (isDisabled) this.close(false);
  }
}

function disabledFlags<T>(entries: readonly FlatOption<T>[]): boolean[] {
  return entries.map((entry) => !!entry.option.disabled);
}

function isPrintable(event: KeyboardEvent): boolean {
  return event.key.length === 1 && !event.ctrlKey && !event.metaKey && !event.altKey;
}

function scrollIntoList(list: HTMLElement, option: HTMLElement): void {
  const top = option.offsetTop;
  const bottom = top + option.offsetHeight;
  if (top < list.scrollTop) list.scrollTop = top;
  else if (bottom > list.scrollTop + list.clientHeight) list.scrollTop = bottom - list.clientHeight;
}
