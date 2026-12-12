import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { IconComponent, IconName } from './icon.component';

@Component({
  standalone: true,
  imports: [IconComponent],
  template: `<app-icon [name]="name()" [decorative]="decorative()" [label]="label()" />`,
})
class HostComponent {
  readonly name = signal<IconName>('eye');
  readonly decorative = signal(true);
  readonly label = signal<string | undefined>(undefined);
}

describe('IconComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  const svg = () => fixture.nativeElement.querySelector('svg') as SVGElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('décoratif par défaut : aria-hidden=true, pas de role', () => {
    expect(svg().getAttribute('aria-hidden')).toBe('true');
    expect(svg().getAttribute('role')).toBeNull();
    expect(svg().getAttribute('aria-label')).toBeNull();
  });

  it('rend le markup de l\'icône demandée', () => {
    host.name.set('clock');
    fixture.detectChanges();
    expect(svg().innerHTML).toContain('polyline');
  });

  it('non décoratif : role=img + aria-label', () => {
    host.decorative.set(false);
    host.label.set('Voir');
    fixture.detectChanges();
    expect(svg().getAttribute('role')).toBe('img');
    expect(svg().getAttribute('aria-label')).toBe('Voir');
    expect(svg().getAttribute('aria-hidden')).toBeNull();
  });

  it('change de markup quand le nom change', () => {
    host.name.set('globe');
    fixture.detectChanges();
    const globe = svg().innerHTML;
    host.name.set('flag');
    fixture.detectChanges();
    expect(svg().innerHTML).not.toBe(globe);
    expect(svg().innerHTML).toContain('path');
  });
});
