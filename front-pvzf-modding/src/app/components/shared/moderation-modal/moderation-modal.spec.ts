import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { ModerationModalComponent } from './moderation-modal';

describe('ModerationModalComponent', () => {
  let fixture: ComponentFixture<ModerationModalComponent>;
  let c: ModerationModalComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ModerationModalComponent, TranslateModule.forRoot()],
    }).compileComponents();
    fixture = TestBed.createComponent(ModerationModalComponent);
    c = fixture.componentInstance;
    fixture.componentRef.setInput('title', 'Confirmer');
    fixture.detectChanges();
  });

  it('fermée par défaut', () => {
    expect(c['isOpen']()).toBeFalse();
    expect(fixture.nativeElement.querySelector('.mod-dialog')).toBeNull();
  });

  it('ouverture réinitialise le motif et rend la modale', () => {
    c['reason'].set('vieux motif');
    fixture.componentRef.setInput('open', true);
    fixture.detectChanges();
    expect(c['isOpen']()).toBeTrue();
    expect(c['reason']()).toBe('');
    expect(fixture.nativeElement.querySelector('.mod-dialog')).not.toBeNull();
  });

  it('canConfirm : sans motif requis -> true', () => {
    expect(c['canConfirm']()).toBeTrue();
  });

  it('canConfirm : motif requis -> false tant que vide', () => {
    fixture.componentRef.setInput('requireReason', true);
    fixture.detectChanges();
    expect(c['canConfirm']()).toBeFalse();
    c['reason'].set('spam');
    expect(c['canConfirm']()).toBeTrue();
  });

  it('canConfirm : false si pending', () => {
    fixture.componentRef.setInput('pending', true);
    fixture.detectChanges();
    expect(c['canConfirm']()).toBeFalse();
  });

  it('onConfirm émet le motif trimé', () => {
    const spy = jasmine.createSpy('confirm');
    c['confirm'].subscribe(spy);
    c['reason'].set('  abus  ');
    c['onConfirm']();
    expect(spy).toHaveBeenCalledWith('abus');
  });

  it('onConfirm bloqué si canConfirm false', () => {
    const spy = jasmine.createSpy('confirm');
    c['confirm'].subscribe(spy);
    fixture.componentRef.setInput('requireReason', true);
    fixture.detectChanges();
    c['onConfirm']();
    expect(spy).not.toHaveBeenCalled();
  });

  it('onCancel émet cancel sauf si pending', () => {
    const spy = jasmine.createSpy('cancel');
    c['dismissed'].subscribe(spy);
    c['onCancel']();
    expect(spy).toHaveBeenCalled();

    spy.calls.reset();
    fixture.componentRef.setInput('pending', true);
    fixture.detectChanges();
    c['onCancel']();
    expect(spy).not.toHaveBeenCalled();
  });

  it('onReasonInput met à jour le signal', () => {
    c['onReasonInput']({ target: { value: 'tap' } } as unknown as Event);
    expect(c['reason']()).toBe('tap');
  });

  it('onBackdrop ferme uniquement au clic sur le fond', () => {
    const spy = jasmine.createSpy('cancel');
    c['dismissed'].subscribe(spy);
    const node = document.createElement('div');
    c['onBackdrop']({ target: node, currentTarget: node } as unknown as MouseEvent);
    expect(spy).toHaveBeenCalled();

    spy.calls.reset();
    c['onBackdrop']({ target: node, currentTarget: document.createElement('div') } as unknown as MouseEvent);
    expect(spy).not.toHaveBeenCalled();
  });

  it('onDialogKeydown Escape déclenche cancel', () => {
    const spy = jasmine.createSpy('cancel');
    c['dismissed'].subscribe(spy);
    const evt = new KeyboardEvent('keydown', { key: 'Escape' });
    spyOn(evt, 'stopPropagation');
    c['onDialogKeydown'](evt);
    expect(spy).toHaveBeenCalled();
    expect(evt.stopPropagation).toHaveBeenCalled();
  });

  it('Escape ferme depuis le dialog comme depuis le fond (clavier porté par le fond)', () => {
    const spy = jasmine.createSpy('cancel');
    c['dismissed'].subscribe(spy);
    fixture.componentRef.setInput('open', true);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;

    root.querySelector('.mod-dialog')!.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }),
    );
    expect(spy).toHaveBeenCalledTimes(1);

    root.querySelector('.mod-backdrop')!.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }),
    );
    expect(spy).toHaveBeenCalledTimes(2);
  });
});
