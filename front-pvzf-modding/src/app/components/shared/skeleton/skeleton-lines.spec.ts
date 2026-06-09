import { ComponentFixture, TestBed } from '@angular/core/testing';

import { SkeletonLinesComponent } from './skeleton-lines';

describe('SkeletonLinesComponent', () => {
  let fixture: ComponentFixture<SkeletonLinesComponent>;
  let component: SkeletonLinesComponent;

  const lineWidths = (): string[] =>
    Array.from(
      fixture.nativeElement.querySelectorAll('span.sk-line'),
    ).map((span) => (span as HTMLElement).style.width);

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SkeletonLinesComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(SkeletonLinesComponent);
    component = fixture.componentInstance;
  });

  it('crée le composant', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('rend 5 lignes par défaut', () => {
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelectorAll('span.sk-line').length,
    ).toBe(5);
  });

  it('rend exactement le nombre de lignes demandé', () => {
    fixture.componentRef.setInput('lines', 3);
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelectorAll('span.sk-line').length,
    ).toBe(3);

    fixture.componentRef.setInput('lines', 0);
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelectorAll('span.sk-line').length,
    ).toBe(0);
  });

  it('applique les largeurs en style et cycle via modulo', () => {
    fixture.componentRef.setInput('widths', ['50%', '25%']);
    fixture.componentRef.setInput('lines', 3);
    fixture.detectChanges();

    expect(lineWidths()).toEqual(['50%', '25%', '50%']);
  });

  it("porte aria-hidden=\"true\" sur l'hôte", () => {
    fixture.detectChanges();
    expect(fixture.nativeElement.getAttribute('aria-hidden')).toBe('true');
  });
});
