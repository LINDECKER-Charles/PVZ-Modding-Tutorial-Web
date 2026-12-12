import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminPanel } from './admin-panel';

@Component({
  standalone: true,
  imports: [AdminPanel],
  template: `<app-admin-panel [title]="title()" [subtitle]="subtitle()" [sprite]="sprite()" [flush]="flush()">
    <span actions>Action</span>
    <p projected>Contenu</p>
  </app-admin-panel>`,
})
class HostComponent {
  readonly title = signal('Panneau');
  readonly subtitle = signal('');
  readonly sprite = signal<string | null>(null);
  readonly flush = signal(false);
}

describe('AdminPanel', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('rend le titre et projette le contenu + les actions', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Panneau');
    expect(text).toContain('Action');
    expect(fixture.nativeElement.querySelector('p[projected]')?.textContent).toContain('Contenu');
  });

  it('affiche le sous-titre quand fourni', () => {
    host.subtitle.set('desc');
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('desc');
  });

  it('rend le sprite décoratif et applique flush', () => {
    host.sprite.set('sun');
    host.flush.set(true);
    fixture.detectChanges();
    const img = fixture.nativeElement.querySelector('img.adm-panel__icon') as HTMLImageElement | null;
    expect(img?.getAttribute('src')).toBe('assets/pvzf/sun.png');
    expect(fixture.nativeElement.querySelector('.adm-panel__body.flush')).toBeTruthy();
  });
});
