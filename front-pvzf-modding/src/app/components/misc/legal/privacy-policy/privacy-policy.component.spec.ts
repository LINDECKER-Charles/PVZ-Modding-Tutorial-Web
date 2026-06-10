import { ComponentFixture, TestBed } from '@angular/core/testing';

import { PrivacyPolicyComponent } from './privacy-policy.component';
import { commonTestProviders } from '../../../../../testing/test-setup';

describe('PrivacyPolicyComponent', () => {
  let component: PrivacyPolicyComponent;
  let fixture: ComponentFixture<PrivacyPolicyComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PrivacyPolicyComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(PrivacyPolicyComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('renders the 9 expected GDPR sections', () => {
    const headings: NodeListOf<HTMLElement> = fixture.nativeElement.querySelectorAll('section h2');
    expect(headings.length).toBe(9);
    expect(headings[0].textContent).toContain('legal.privacy.sections.controller.title');
    expect(headings[5].textContent).toContain('legal.privacy.sections.rights.title');
    expect(headings[7].textContent).toContain('legal.privacy.sections.cookies.title');
  });

  it('renders the collected-data list with its 6 items', () => {
    const dataSection: HTMLElement = fixture.nativeElement.querySelector(
      'section[aria-labelledby="legal-privacy-sections-data"]',
    );
    const items = dataSection.querySelectorAll('ul li');
    expect(items.length).toBe(6);
    expect(items[0].textContent).toContain('legal.privacy.sections.data.items.account');
    expect(items[3].textContent).toContain('legal.privacy.sections.data.items.technical');
  });

  it('renders the cookies section without a consent banner dependency (3 paragraphs)', () => {
    const cookiesSection: HTMLElement = fixture.nativeElement.querySelector(
      'section[aria-labelledby="legal-privacy-sections-cookies"]',
    );
    expect(cookiesSection.querySelectorAll('p').length).toBe(3);
  });
});
