import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminModeration } from './admin-moderation';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('AdminModeration', () => {
  let component: AdminModeration;
  let fixture: ComponentFixture<AdminModeration>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminModeration],
      providers: [...commonTestProviders()]
    })
    .compileComponents();

    fixture = TestBed.createComponent(AdminModeration);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
