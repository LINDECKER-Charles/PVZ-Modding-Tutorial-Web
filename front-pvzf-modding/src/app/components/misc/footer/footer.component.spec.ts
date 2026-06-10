import { ComponentFixture, TestBed } from '@angular/core/testing';

import { FooterComponent } from './footer.component';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('FooterComponent', () => {
  let component: FooterComponent;
  let fixture: ComponentFixture<FooterComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [FooterComponent],
      providers: [...commonTestProviders()]
    })
    .compileComponents();
    
    fixture = TestBed.createComponent(FooterComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('renders the legal navigation column with the three legal links', () => {
    const links: HTMLAnchorElement[] = Array.from(
      fixture.nativeElement.querySelectorAll('nav a.footer-link'),
    );
    const texts = links.map((a) => a.textContent?.trim());

    expect(texts).toContain('footer.legal.notice');
    expect(texts).toContain('footer.legal.privacy');
    expect(texts).toContain('footer.legal.terms');
  });

  it('points the legal links to the localized legal routes', () => {
    const hrefs: string[] = Array.from(
      fixture.nativeElement.querySelectorAll('nav a.footer-link[href]'),
    ).map((a) => (a as HTMLAnchorElement).getAttribute('href') ?? '');

    expect(hrefs.some((h) => h.endsWith('/mentions-legales'))).toBeTrue();
    expect(hrefs.some((h) => h.endsWith('/confidentialite'))).toBeTrue();
    expect(hrefs.some((h) => h.endsWith('/cgu'))).toBeTrue();
  });
});
