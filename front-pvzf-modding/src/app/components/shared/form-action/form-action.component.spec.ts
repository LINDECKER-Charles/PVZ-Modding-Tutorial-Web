import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { FormActionComponent } from './form-action.component';
import { commonTestProviders } from '../../../../testing/test-setup';

@Component({
  standalone: true,
  imports: [FormActionComponent],
  template: `<app-form-action
    [backLink]="backLink"
    [backLabelKey]="backLabelKey"
    [eyebrowKey]="eyebrowKey"
    [titleKey]="titleKey"
    [leadKey]="leadKey"
    [titleId]="titleId"
    [error]="error"
    [success]="success"
    [danger]="danger"
  >
    <p projected>Body</p>
  </app-form-action>`,
})
class HostComponent {
  backLink: string | null = null;
  backLabelKey: string | null = null;
  eyebrowKey: string | null = null;
  titleKey: string | null = 'screen.title';
  leadKey: string | null = null;
  titleId: string | null = 't1';
  error: string | null = null;
  success: string | null = null;
  danger = false;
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
    host.backLink = '/login';
    host.backLabelKey = 'back';
    fixture.detectChanges();
    expect(el('.action-back')).not.toBeNull();
  });

  it('affiche eyebrow et lead', () => {
    host.eyebrowKey = 'eye';
    host.leadKey = 'lead';
    fixture.detectChanges();
    expect(el('.eyebrow')).not.toBeNull();
    expect(el('.action-lead')).not.toBeNull();
  });

  it('affiche les alertes error/success', () => {
    host.error = 'Boom';
    host.success = 'OK';
    fixture.detectChanges();
    expect(el('.action-alert-danger')?.textContent).toContain('Boom');
    expect(el('.action-alert-success')?.textContent).toContain('OK');
  });

  it('variante danger applique les classes', () => {
    host.danger = true;
    fixture.detectChanges();
    expect(el('.action-hero-danger')).not.toBeNull();
    expect(el('.action-card-danger')).not.toBeNull();
  });

  it('pose aria-labelledby = titleId', () => {
    expect(el('.action-card')?.getAttribute('aria-labelledby')).toBe('t1');
  });
});
