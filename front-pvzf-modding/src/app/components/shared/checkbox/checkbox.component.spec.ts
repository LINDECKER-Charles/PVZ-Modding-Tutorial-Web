import { ComponentFixture, TestBed } from '@angular/core/testing';

import { CheckboxComponent } from './checkbox.component';

describe('CheckboxComponent', () => {
  let fixture: ComponentFixture<CheckboxComponent>;
  let component: CheckboxComponent;

  const input = () => fixture.nativeElement.querySelector('input') as HTMLInputElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [CheckboxComponent] }).compileComponents();
    fixture = TestBed.createComponent(CheckboxComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('writeValue : coerce en booléen', () => {
    component.writeValue(null);
    expect(component.checked()).toBeFalse();
    component.writeValue('truthy' as never);
    expect(component.checked()).toBeTrue();
  });

  it('onInputChange : met à jour le signal + notifie onChange', () => {
    const onChange = jasmine.createSpy('onChange');
    const onTouched = jasmine.createSpy('onTouched');
    component.registerOnChange(onChange);
    component.registerOnTouched(onTouched);

    input().checked = true;
    input().dispatchEvent(new Event('change'));

    expect(component.checked()).toBeTrue();
    expect(onChange).toHaveBeenCalledWith(true);
    expect(onTouched).toHaveBeenCalled();
  });

  it('setChecked ne renotifie pas si valeur identique', () => {
    const onChange = jasmine.createSpy('onChange');
    component.registerOnChange(onChange);
    // déjà false -> input change à false ne doit pas notifier
    input().checked = false;
    input().dispatchEvent(new Event('change'));
    expect(onChange).not.toHaveBeenCalled();
  });

  it('disabled (input) bloque le toggle', () => {
    fixture.componentRef.setInput('disabled', true);
    fixture.detectChanges();
    const onChange = jasmine.createSpy('onChange');
    component.registerOnChange(onChange);
    input().dispatchEvent(new Event('change'));
    expect(onChange).not.toHaveBeenCalled();
    expect((component as any).isDisabled).toBeTrue();
  });

  it('setDisabledState (CVA) participe à isDisabled', () => {
    component.setDisabledState(true);
    fixture.detectChanges();
    expect((component as any).isDisabled).toBeTrue();
  });

  it('onBlur notifie touched', () => {
    const onTouched = jasmine.createSpy('onTouched');
    component.registerOnTouched(onTouched);
    input().dispatchEvent(new Event('blur'));
    expect(onTouched).toHaveBeenCalled();
  });

  it('rend le label et le mode switch', () => {
    fixture.componentRef.setInput('label', 'Activer');
    fixture.componentRef.setInput('switch', true);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.pvz-checkbox__label').textContent).toContain('Activer');
    expect(input().getAttribute('role')).toBe('switch');
  });
});
