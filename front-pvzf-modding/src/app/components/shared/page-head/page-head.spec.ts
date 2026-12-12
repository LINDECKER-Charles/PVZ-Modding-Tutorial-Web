import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { PageHeadComponent } from './page-head';

@Component({
  standalone: true,
  imports: [PageHeadComponent],
  template: `<app-page-head [kicker]="kicker()" [heading]="heading()" [lead]="lead()">
    <button actions>Act</button>
  </app-page-head>`,
})
class HostComponent {
  readonly kicker = signal<string | null>(null);
  readonly heading = signal('The Forum');
  readonly lead = signal<string | null>(null);
}

describe('PageHeadComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  const el = (sel: string) => fixture.nativeElement.querySelector(sel) as HTMLElement | null;

  it('affiche le titre', () => {
    expect(el('.ph-title')?.textContent?.trim()).toBe('The Forum');
  });

  it('masque kicker et lead par défaut', () => {
    expect(el('.ph-kicker')).toBeNull();
    expect(el('.ph-lead')).toBeNull();
  });

  it('affiche kicker et lead quand fournis', () => {
    host.kicker.set('🪧 Community');
    host.lead.set('Ask, share, fuse.');
    fixture.detectChanges();
    expect(el('.ph-kicker')?.textContent?.trim()).toBe('🪧 Community');
    expect(el('.ph-lead')?.textContent?.trim()).toBe('Ask, share, fuse.');
  });

  it('projette le slot actions', () => {
    expect(el('.ph-actions button[actions]')?.textContent?.trim()).toBe('Act');
  });
});
