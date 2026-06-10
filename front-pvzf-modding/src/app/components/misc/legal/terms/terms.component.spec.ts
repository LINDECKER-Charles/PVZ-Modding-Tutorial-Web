import { ComponentFixture, TestBed } from '@angular/core/testing';

import { TermsComponent } from './terms.component';
import { commonTestProviders } from '../../../../../testing/test-setup';

describe('TermsComponent', () => {
  let component: TermsComponent;
  let fixture: ComponentFixture<TermsComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TermsComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(TermsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('renders the 7 expected sections', () => {
    const headings: NodeListOf<HTMLElement> = fixture.nativeElement.querySelectorAll('section h2');
    expect(headings.length).toBe(7);
    expect(headings[0].textContent).toContain('legal.terms.sections.object.title');
    expect(headings[3].textContent).toContain('legal.terms.sections.conduct.title');
    expect(headings[6].textContent).toContain('legal.terms.sections.law.title');
  });

  it('renders the conduct rules list with its 5 items', () => {
    const conductSection: HTMLElement = fixture.nativeElement.querySelector(
      'section[aria-labelledby="legal-terms-sections-conduct"]',
    );
    const items = conductSection.querySelectorAll('ul li');
    expect(items.length).toBe(5);
    expect(items[0].textContent).toContain('legal.terms.sections.conduct.items.illegal');
  });
});
