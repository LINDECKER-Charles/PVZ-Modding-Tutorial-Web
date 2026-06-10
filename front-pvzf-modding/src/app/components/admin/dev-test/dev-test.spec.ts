import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { of } from 'rxjs';

import { DevTest } from './dev-test';
import { LanguageService } from '../../../services/core/language';
import { I18nService } from '../../../services/request/i18n/i18n.service';

describe('DevTest', () => {
  let fixture: ComponentFixture<DevTest>;

  beforeEach(async () => {
    const i18n = jasmine.createSpyObj<I18nService>('I18nService', ['detect', 'getLanguages']);
    i18n.detect.and.returnValue(of({ language: 'fr' }));
    i18n.getLanguages.and.returnValue(of([]));

    await TestBed.configureTestingModule({
      imports: [DevTest, TranslateModule.forRoot()],
      providers: [
        { provide: LanguageService, useValue: { current: signal('fr'), setLanguage: () => {} } as unknown as LanguageService },
        { provide: I18nService, useValue: i18n },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(DevTest);
    fixture.detectChanges();
  });

  it('se crée et embarque le module de détection de langue', () => {
    expect(fixture.componentInstance).toBeTruthy();
    expect(fixture.nativeElement.querySelector('app-lang-detection-test')).not.toBeNull();
  });
});
