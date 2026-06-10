import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { PasswordInputComponent } from './password-input.component';

describe('PasswordInputComponent', () => {
  let fixture: ComponentFixture<PasswordInputComponent>;
  let component: PasswordInputComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PasswordInputComponent, TranslateModule.forRoot()],
    }).compileComponents();
    fixture = TestBed.createComponent(PasswordInputComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('writeValue : pose la valeur (null -> chaîne vide)', () => {
    component.writeValue('secret');
    expect(component.value()).toBe('secret');
    component.writeValue(null);
    expect(component.value()).toBe('');
  });

  it('onInput propage la valeur via onChange', () => {
    const onChange = jasmine.createSpy('onChange');
    component.registerOnChange(onChange);
    component.onInput('abc');
    expect(component.value()).toBe('abc');
    expect(onChange).toHaveBeenCalledWith('abc');
  });

  it('getValue lit la valeur du champ', () => {
    const evt = { target: { value: 'xy' } } as unknown as Event;
    expect(component.getValue(evt)).toBe('xy');
  });

  it('toggle bascule la visibilité', () => {
    expect(component.showPassword()).toBeFalse();
    component.toggle();
    expect(component.showPassword()).toBeTrue();
  });

  it('toggle no-op quand désactivé', () => {
    component.setDisabledState(true);
    component.toggle();
    expect(component.showPassword()).toBeFalse();
  });

  it('disabled : getter/setter via signal', () => {
    component.disabled = true;
    expect(component.disabled).toBeTrue();
    expect(component.disabledSignal()).toBeTrue();
  });

  it('setDisabledState (CVA)', () => {
    component.setDisabledState(true);
    expect(component.disabledSignal()).toBeTrue();
  });

  it('onBlur notifie touched', () => {
    const onTouched = jasmine.createSpy('onTouched');
    component.registerOnTouched(onTouched);
    component.onBlur();
    expect(onTouched).toHaveBeenCalled();
  });
});
