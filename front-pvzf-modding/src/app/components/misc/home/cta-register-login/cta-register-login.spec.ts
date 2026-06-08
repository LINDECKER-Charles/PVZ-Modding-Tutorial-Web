import { ComponentFixture, TestBed } from '@angular/core/testing';

import { CtaRegisterLogin } from './cta-register-login';
import { commonTestProviders } from '../../../../../testing/test-setup';

describe('CtaRegisterLogin', () => {
  let component: CtaRegisterLogin;
  let fixture: ComponentFixture<CtaRegisterLogin>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [CtaRegisterLogin],
      providers: [...commonTestProviders()]
    })
    .compileComponents();

    fixture = TestBed.createComponent(CtaRegisterLogin);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
