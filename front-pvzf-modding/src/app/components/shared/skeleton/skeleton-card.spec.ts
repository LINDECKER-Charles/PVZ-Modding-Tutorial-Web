import { ComponentFixture, TestBed } from '@angular/core/testing';

import { SkeletonCardComponent } from './skeleton-card';

describe('SkeletonCardComponent', () => {
  let fixture: ComponentFixture<SkeletonCardComponent>;
  let component: SkeletonCardComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SkeletonCardComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(SkeletonCardComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('crée le composant', () => {
    expect(component).toBeTruthy();
  });

  it('rend la silhouette de carte (carte, titre, pastille, pied)', () => {
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.sk-card')).toBeTruthy();
    expect(el.querySelector('.sk-title')).toBeTruthy();
    expect(el.querySelector('.sk-circle')).toBeTruthy();
    expect(el.querySelector('.sk-card-foot')).toBeTruthy();
  });

  it("porte aria-hidden=\"true\" sur l'hôte", () => {
    expect(fixture.nativeElement.getAttribute('aria-hidden')).toBe('true');
  });
});
