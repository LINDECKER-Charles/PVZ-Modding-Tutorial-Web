import { ComponentFixture, TestBed } from '@angular/core/testing';

import { EditNameComponent } from './edit-name.component';
import { commonTestProviders } from '../../../../../testing/test-setup';

describe('EditNameComponent', () => {
  let component: EditNameComponent;
  let fixture: ComponentFixture<EditNameComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EditNameComponent],
      providers: [...commonTestProviders()]
    })
    .compileComponents();
    
    fixture = TestBed.createComponent(EditNameComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
