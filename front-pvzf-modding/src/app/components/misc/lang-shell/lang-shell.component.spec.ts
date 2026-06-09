import { ComponentFixture, TestBed } from '@angular/core/testing';

import { LangShellComponent } from './lang-shell.component';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('LangShellComponent', () => {
  let fixture: ComponentFixture<LangShellComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LangShellComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();
    fixture = TestBed.createComponent(LangShellComponent);
    fixture.detectChanges();
  });

  it('crée le composant et rend un router-outlet', () => {
    expect(fixture.componentInstance).toBeTruthy();
    expect(fixture.nativeElement.querySelector('router-outlet')).not.toBeNull();
  });
});
