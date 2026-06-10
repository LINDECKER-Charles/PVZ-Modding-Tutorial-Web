import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { MediaCompareComponent } from './media-compare';
import { CompareMedia } from '../../../models/tutorial/tutorial.model';

describe('MediaCompareComponent', () => {
  let fixture: ComponentFixture<MediaCompareComponent>;
  let c: MediaCompareComponent;

  function set(value: CompareMedia | null) {
    fixture.componentRef.setInput('compare', value);
    fixture.detectChanges();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MediaCompareComponent, TranslateModule.forRoot()],
    }).compileComponents();
    fixture = TestBed.createComponent(MediaCompareComponent);
    c = fixture.componentInstance;
    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[], p?: object) =>
      p ? `${k}:${JSON.stringify(p)}` : (k as string),
    );
  });

  it('position par défaut 50', () => {
    set({ beforeUrl: 'a', afterUrl: 'b' });
    expect(c['position']()).toBe(50);
  });

  it('labels : valeur fournie ou fallback i18n', () => {
    set({ beforeUrl: 'a', afterUrl: 'b', beforeLabel: '  Avant ' });
    expect(c['beforeLabel']()).toBe('Avant');
    expect(c['afterLabel']()).toBe('shared.media.compareAfter');
  });

  it('onInput clampe entre 0 et 100', () => {
    set({ beforeUrl: 'a', afterUrl: 'b' });
    c['onInput']({ target: { value: '120' } } as unknown as Event);
    expect(c['position']()).toBe(100);
    c['onInput']({ target: { value: '-5' } } as unknown as Event);
    expect(c['position']()).toBe(0);
    c['onInput']({ target: { value: '42' } } as unknown as Event);
    expect(c['position']()).toBe(42);
  });

  it('onInput ignore NaN', () => {
    set({ beforeUrl: 'a', afterUrl: 'b' });
    c['onInput']({ target: { value: 'abc' } } as unknown as Event);
    expect(c['position']()).toBe(50);
  });

  it('valueText interpole before/after', () => {
    set({ beforeUrl: 'a', afterUrl: 'b' });
    c['position'].set(70);
    const text = c['valueText']();
    expect(text).toContain('"after":70');
    expect(text).toContain('"before":30');
  });
});
