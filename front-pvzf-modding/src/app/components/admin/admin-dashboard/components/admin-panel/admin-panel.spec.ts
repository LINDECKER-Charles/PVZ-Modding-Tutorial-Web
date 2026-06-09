import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminPanel } from './admin-panel';

@Component({
  standalone: true,
  imports: [AdminPanel],
  template: `<app-admin-panel [title]="title" [subtitle]="subtitle">
    <p projected>Contenu</p>
  </app-admin-panel>`,
})
class HostComponent {
  title = 'Panneau';
  subtitle = '';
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

  it('rend le titre et projette le contenu', () => {
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Panneau');
    expect(fixture.nativeElement.querySelector('p[projected]')?.textContent).toContain('Contenu');
  });

  it('affiche le sous-titre quand fourni', () => {
    host.subtitle = 'desc';
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('desc');
  });
});
