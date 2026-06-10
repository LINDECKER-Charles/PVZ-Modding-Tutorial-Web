import { ComponentFixture, TestBed } from '@angular/core/testing';

import { LegalNoticeComponent } from './legal-notice.component';
import { commonTestProviders } from '../../../../../testing/test-setup';

describe('LegalNoticeComponent', () => {
  let component: LegalNoticeComponent;
  let fixture: ComponentFixture<LegalNoticeComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LegalNoticeComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(LegalNoticeComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('renders the page title from i18n', () => {
    const h1: HTMLElement = fixture.nativeElement.querySelector('h1');
    expect(h1.textContent).toContain('legal.notice.title');
  });

  it('renders the 6 expected sections with h2 headings', () => {
    const headings: NodeListOf<HTMLElement> = fixture.nativeElement.querySelectorAll('section h2');
    expect(headings.length).toBe(6);
    expect(headings[0].textContent).toContain('legal.notice.sections.editor.title');
    expect(headings[2].textContent).toContain('legal.notice.sections.hosting.title');
    expect(headings[5].textContent).toContain('legal.notice.sections.liability.title');
  });

  it('links each section heading to its section via aria-labelledby', () => {
    const sections: NodeListOf<HTMLElement> = fixture.nativeElement.querySelectorAll('section');
    sections.forEach((section) => {
      const labelledBy = section.getAttribute('aria-labelledby');
      const heading = section.querySelector('h2');
      expect(labelledBy).toBeTruthy();
      expect(heading?.id).toBe(labelledBy!);
    });
  });
});
