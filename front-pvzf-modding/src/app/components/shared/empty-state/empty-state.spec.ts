import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { EmptyStateComponent } from './empty-state';

@Component({
  standalone: true,
  imports: [EmptyStateComponent],
  template: `<app-empty-state><button class="cta">Go</button></app-empty-state>`,
})
class HostComponent {}

describe('EmptyStateComponent', () => {
  let fixture: ComponentFixture<EmptyStateComponent>;
  let component: EmptyStateComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EmptyStateComponent, TranslateModule.forRoot()],
    }).compileComponents();

    fixture = TestBed.createComponent(EmptyStateComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('crée le composant', () => {
    expect(component).toBeTruthy();
  });

  it("affiche la clé 'common.empty' par défaut et masque le message", () => {
    const el: HTMLElement = fixture.nativeElement;

    expect(el.querySelector('.state-title')?.textContent?.trim()).toBe('common.empty');
    expect(el.querySelector('.state-message')).toBeNull();
  });

  it('affiche le titre et le message fournis', () => {
    fixture.componentRef.setInput('title', 'Aucun résultat');
    fixture.componentRef.setInput('message', 'Essayez un autre filtre');
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.state-title')?.textContent?.trim()).toBe('Aucun résultat');
    expect(el.querySelector('.state-message')?.textContent?.trim()).toBe('Essayez un autre filtre');
  });

  it("résout la mascotte selon l'input mascot", () => {
    const img = (): HTMLImageElement =>
      fixture.nativeElement.querySelector('img.state-mascot');

    fixture.componentRef.setInput('mascot', 'idle');
    fixture.detectChanges();
    expect(img().getAttribute('src')).toContain('mascotte-idle.png');

    fixture.componentRef.setInput('mascot', 'thinking');
    fixture.detectChanges();
    expect(img().getAttribute('src')).toContain('mascotte-thinking.png');
  });

  it('rend la mascotte décorative (alt vide, aria-hidden)', () => {
    const img: HTMLImageElement = fixture.nativeElement.querySelector('img.state-mascot');

    expect(img.getAttribute('alt')).toBe('');
    expect(img.getAttribute('aria-hidden')).toBe('true');
  });

  it('projette le contenu dans .state-cta', () => {
    const hostFixture = TestBed.createComponent(HostComponent);
    hostFixture.detectChanges();

    expect(hostFixture.nativeElement.querySelector('.state-cta .cta')).not.toBeNull();
  });
});
