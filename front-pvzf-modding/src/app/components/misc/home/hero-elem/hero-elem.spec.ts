import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { HeroElem } from './hero-elem';

describe('HeroElem', () => {
  let component: HeroElem;
  let fixture: ComponentFixture<HeroElem>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HeroElem, TranslateModule.forRoot()]
    })
    .compileComponents();

    fixture = TestBed.createComponent(HeroElem);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
