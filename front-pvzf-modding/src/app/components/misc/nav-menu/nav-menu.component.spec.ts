import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { NavMenuComponent } from './nav-menu.component';

describe('NavMenuComponent', () => {
  let fixture: ComponentFixture<NavMenuComponent>;
  let component: NavMenuComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [NavMenuComponent],
      providers: [provideRouter([])],
    }).compileComponents();
    fixture = TestBed.createComponent(NavMenuComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('label', 'Menu');
    fixture.detectChanges();
  });

  it('fermé par défaut', () => {
    expect(component.open()).toBeFalse();
    expect((component as any).hostOpenClass).toBeFalse();
  });

  it('toggle bascule, close ferme', () => {
    component.toggle();
    expect(component.open()).toBeTrue();
    component.toggle();
    expect(component.open()).toBeFalse();
    component.toggle();
    component.close();
    expect(component.open()).toBeFalse();
  });

  it('hostAlignClass selon align', () => {
    expect((component as any).hostAlignClass).toBeFalse();
    fixture.componentRef.setInput('align', 'end');
    fixture.detectChanges();
    expect((component as any).hostAlignClass).toBeTrue();
  });

  it('clic extérieur ferme quand ouvert', () => {
    component.toggle();
    const outside = document.createElement('div');
    document.body.appendChild(outside);
    component.onDocumentClick({ target: outside } as unknown as MouseEvent);
    expect(component.open()).toBeFalse();
    outside.remove();
  });

  it('clic intérieur ne ferme pas', () => {
    component.toggle();
    const inside = fixture.nativeElement as HTMLElement;
    component.onDocumentClick({ target: inside } as unknown as MouseEvent);
    expect(component.open()).toBeTrue();
  });

  it('onDocumentClick no-op si fermé', () => {
    component.onDocumentClick({ target: document.body } as unknown as MouseEvent);
    expect(component.open()).toBeFalse();
  });

  it('Escape ferme', () => {
    component.toggle();
    component.onEscape();
    expect(component.open()).toBeFalse();
  });
});
