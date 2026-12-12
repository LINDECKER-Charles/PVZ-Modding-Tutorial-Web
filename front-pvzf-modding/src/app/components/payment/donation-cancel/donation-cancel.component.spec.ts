import { ComponentFixture, TestBed } from '@angular/core/testing';

import { DonationCancelComponent } from './donation-cancel.component';
import { commonTestProviders } from '../../../../testing/test-setup';
import { pageHeadingIssues } from '../../../../testing/page-heading';

describe('DonationCancelComponent', () => {
  let fixture: ComponentFixture<DonationCancelComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [DonationCancelComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();
    fixture = TestBed.createComponent(DonationCancelComponent);
    fixture.detectChanges();
  });

  it('se crée et rend du contenu', () => {
    expect(fixture.componentInstance).toBeTruthy();
    expect((fixture.nativeElement as HTMLElement).childElementCount).toBeGreaterThan(0);
  });

  it('expose un h1 unique', () => {
    expect(pageHeadingIssues(fixture.nativeElement as HTMLElement)).toEqual([]);
  });
});
