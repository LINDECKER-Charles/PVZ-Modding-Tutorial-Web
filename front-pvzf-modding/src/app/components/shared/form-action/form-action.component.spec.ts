import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { FormActionComponent } from './form-action.component';
import { commonTestProviders } from '../../../../testing/test-setup';

@Component({
  standalone: true,
  imports: [FormActionComponent],
  template: `<app-form-action
    [backLink]="backLink()"
    [backLabelKey]="backLabelKey()"
    [eyebrowKey]="eyebrowKey()"
    [titleKey]="titleKey()"
    [leadKey]="leadKey()"
    [titleId]="titleId()"
    [error]="error()"
    [success]="success()"
    [danger]="danger()"
  >
    <p projected>Body</p>
  </app-form-action>`,
})
class HostComponent {
  readonly backLink = signal<string | null>(null);
  readonly backLabelKey = signal<string | null>(null);
  readonly eyebrowKey = signal<string | null>(null);
  readonly titleKey = signal<string | null>('screen.title');
  readonly leadKey = signal<string | null>(null);
  readonly titleId = signal<string | null>('t1');
  readonly error = signal<string | null>(null);
  readonly success = signal<string | null>(null);
  readonly danger = signal(false);
}

describe('FormActionComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  const el = (sel: string) => fixture.nativeElement.querySelector(sel) as HTMLElement | null;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('masque lien retour, eyebrow, lead, alertes par défaut', () => {
    expect(el('.action-back')).toBeNull();
    expect(el('.eyebrow')).toBeNull();
    expect(el('.action-lead')).toBeNull();
    expect(el('.action-alert-danger')).toBeNull();
    expect(el('.action-alert-success')).toBeNull();
  });

  it('projette le contenu', () => {
    expect(el('p[projected]')?.textContent).toContain('Body');
  });

  it('affiche le lien retour quand backLink fourni', () => {
    host.backLink.set('/login');
    host.backLabelKey.set('back');
    fixture.detectChanges();
    expect(el('.action-back')).not.toBeNull();
  });

  it('affiche eyebrow et lead', () => {
    host.eyebrowKey.set('eye');
    host.leadKey.set('lead');
    fixture.detectChanges();
    expect(el('.eyebrow')).not.toBeNull();
    expect(el('.action-lead')).not.toBeNull();
  });

  it('affiche les alertes error/success', () => {
    host.error.set('Boom');
    host.success.set('OK');
    fixture.detectChanges();
    expect(el('.action-alert-danger')?.textContent).toContain('Boom');
    expect(el('.action-alert-success')?.textContent).toContain('OK');
  });

  it('variante danger applique les classes', () => {
    host.danger.set(true);
    fixture.detectChanges();
    expect(el('.action-hero-danger')).not.toBeNull();
    expect(el('.action-card-danger')).not.toBeNull();
  });

  it('pose aria-labelledby = titleId', () => {
    expect(el('.action-card')?.getAttribute('aria-labelledby')).toBe('t1');
  });
});
