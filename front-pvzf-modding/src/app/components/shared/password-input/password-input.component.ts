import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, Input, forwardRef, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'app-password-input',
  standalone: true,
  imports: [CommonModule, TranslateModule],
  templateUrl: './password-input.component.html',
  styleUrl: './password-input.component.css',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => PasswordInputComponent),
      multi: true,
    },
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PasswordInputComponent implements ControlValueAccessor {
  @Input() id: string = '';
  @Input() placeholder: string = '••••••••';
  @Input() autocomplete: string = 'current-password';
  @Input() required: boolean = false;

  /**
   * État pilotable à la fois par `@Input` (usage hors form) et par le contrat
   * CVA (`setDisabledState`) ; signal pour rester réactif en zoneless.
   */
  @Input()
  set disabled(value: boolean) {
    this.disabledSignal.set(value);
  }
  get disabled(): boolean {
    return this.disabledSignal();
  }

  // État d'affichage asynchrone (writeValue/setDisabledState appelés par les
  // Forms hors cycle CD du composant) exposé en signals pour l'OnPush zoneless.
  public readonly value = signal<string>('');
  public readonly showPassword = signal<boolean>(false);
  public readonly disabledSignal = signal<boolean>(false);

  private onChange: (value: string) => void = () => {};
  private onTouched: () => void = () => {};

  public toggle(): void {
    if (this.disabledSignal()) return;
    this.showPassword.update((v) => !v);
  }

  public getValue(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  public onInput(value: string): void {
    this.value.set(value);
    this.onChange(value);
  }

  public onBlur(): void {
    this.onTouched();
  }

  public writeValue(value: string | null): void {
    this.value.set(value ?? '');
  }

  public registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  public registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  public setDisabledState(isDisabled: boolean): void {
    this.disabledSignal.set(isDisabled);
  }
}
