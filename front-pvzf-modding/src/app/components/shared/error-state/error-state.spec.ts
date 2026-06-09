import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { ErrorStateComponent } from './error-state';

describe('ErrorStateComponent', () => {
  let fixture: ComponentFixture<ErrorStateComponent>;
  let component: ErrorStateComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ErrorStateComponent, TranslateModule.forRoot()],
    }).compileComponents();

    fixture = TestBed.createComponent(ErrorStateComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('crée le composant', () => {
    expect(component).toBeTruthy();
  });

  it('affiche les clés par défaut et le bouton réessayer', () => {
    const el: HTMLElement = fixture.nativeElement;

    expect(el.querySelector('.state-title')?.textContent?.trim()).toBe('shared.ui.errorState.title');
    expect(el.querySelector('.state-message')?.textContent?.trim()).toBe('shared.ui.errorState.message');
    expect(el.querySelector('.btn-retry')).not.toBeNull();
  });

  it('affiche le titre et le message fournis', () => {
    fixture.componentRef.setInput('title', 'Oups');
    fixture.componentRef.setInput('message', 'Une erreur est survenue');
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.state-title')?.textContent?.trim()).toBe('Oups');
    expect(el.querySelector('.state-message')?.textContent?.trim()).toBe('Une erreur est survenue');
  });

  it('masque le bouton réessayer quand retryable est faux', () => {
    fixture.componentRef.setInput('retryable', false);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.btn-retry')).toBeNull();
  });

  it('émet retry au clic sur le bouton', () => {
    let emitted = false;
    component.retry.subscribe(() => (emitted = true));

    (fixture.nativeElement.querySelector('.btn-retry') as HTMLButtonElement).click();

    expect(emitted).toBeTrue();
  });
});
