import { ComponentFixture, TestBed } from '@angular/core/testing';

import { DonationSuccessComponent } from './donation-success.component';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('DonationSuccessComponent', () => {
  let fixture: ComponentFixture<DonationSuccessComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [DonationSuccessComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();
    fixture = TestBed.createComponent(DonationSuccessComponent);
    fixture.detectChanges();
  });

  it('se crée et rend du contenu', () => {
    expect(fixture.componentInstance).toBeTruthy();
    expect((fixture.nativeElement as HTMLElement).childElementCount).toBeGreaterThan(0);
  });
});
