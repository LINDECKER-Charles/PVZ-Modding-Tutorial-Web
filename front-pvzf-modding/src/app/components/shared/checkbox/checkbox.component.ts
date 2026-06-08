import { ChangeDetectionStrategy, Component, forwardRef, input, model, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

/**
 * PvZ-themed checkbox / toggle.
 *
 * Dual API:
 *  - Reactive forms / ngModel via ControlValueAccessor (NG_VALUE_ACCESSOR).
 *  - Template two-way binding `[(checked)]` (model signal) + `(checkedChange)`.
 *
 * The model signal and the CVA value are kept in sync: whichever entry point
 * mutates the state pushes through `setChecked`, which writes the signal and
 * notifies the form via `onChange`.
 */
@Component({
  selector: 'pvz-checkbox',
  standalone: true,
  templateUrl: './checkbox.component.html',
  styleUrl: './checkbox.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => CheckboxComponent),
      multi: true,
    },
  ],
})
export class CheckboxComponent implements ControlValueAccessor {
  /** Visible label rendered next to the control (optional). */
  public readonly label = input<string | undefined>(undefined);

  /** Accessible name when no visible label is provided (or to override it). */
  public readonly ariaLabel = input<string | undefined>(undefined);

  /** Render as a sliding switch instead of a check box. */
  public readonly switch = input(false);

  /** Template-driven disabled input. Merged with the CVA `setDisabledState`. */
  public readonly disabled = input(false);

  /** Two-way bindable checked state — `[(checked)]`. Also emits `(checkedChange)`. */
  public readonly checked = model(false);

  /** Disabled flag coming from the reactive-forms layer (`setDisabledState`). */
  protected readonly cvaDisabled = signal(false);

  /** Effective disabled = template input OR forms-driven state. */
  protected get isDisabled(): boolean {
    return this.disabled() || this.cvaDisabled();
  }

  private onChange: (value: boolean) => void = () => {};
  private onTouched: () => void = () => {};

  /** User-driven toggle from the native input. */
  protected onInputChange(event: Event): void {
    if (this.isDisabled) {
      return;
    }
    const value = (event.target as HTMLInputElement).checked;
    this.setChecked(value);
    this.onTouched();
  }

  /** Mark control as touched on blur (forms integration). */
  protected onBlur(): void {
    this.onTouched();
  }

  private setChecked(value: boolean): void {
    if (this.checked() === value) {
      return;
    }
    this.checked.set(value);
    this.onChange(value);
  }

  // ===== ControlValueAccessor =====
  public writeValue(value: boolean | null | undefined): void {
    this.checked.set(!!value);
  }

  public registerOnChange(fn: (value: boolean) => void): void {
    this.onChange = fn;
  }

  public registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  public setDisabledState(isDisabled: boolean): void {
    this.cvaDisabled.set(isDisabled);
  }
}
