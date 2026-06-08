import { CommonModule } from '@angular/common';
import { Component, Input, forwardRef } from '@angular/core';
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
})
export class PasswordInputComponent implements ControlValueAccessor {
  @Input() id: string = '';
  @Input() placeholder: string = '••••••••';
  @Input() autocomplete: string = 'current-password';
  @Input() required: boolean = false;
  @Input() disabled: boolean = false;

  public value: string = '';
  public showPassword: boolean = false;

  private onChange: (value: string) => void = () => {};
  private onTouched: () => void = () => {};

  public toggle(): void {
    if (this.disabled) return;
    this.showPassword = !this.showPassword;
  }

  public getValue(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  public onInput(value: string): void {
    this.value = value;
    this.onChange(value);
  }

  public onBlur(): void {
    this.onTouched();
  }

  public writeValue(value: string | null): void {
    this.value = value ?? '';
  }

  public registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  public registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  public setDisabledState(isDisabled: boolean): void {
    this.disabled = isDisabled;
  }
}
