import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { SupporterBadgeComponent } from './supporter-badge.component';

describe('SupporterBadgeComponent', () => {
  let fixture: ComponentFixture<SupporterBadgeComponent>;
  let component: SupporterBadgeComponent;

  const daysAgo = (n: number) => new Date(Date.now() - n * 86_400_000).toISOString();

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SupporterBadgeComponent, TranslateModule.forRoot()],
    }).compileComponents();
    fixture = TestBed.createComponent(SupporterBadgeComponent);
    component = fixture.componentInstance;
    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[], p?: object) =>
      p ? `${k}:${JSON.stringify(p)}` : (k as string),
    );
  });

  function setSince(value: string | null | undefined) {
    fixture.componentRef.setInput('since', value);
    fixture.detectChanges();
  }

  it('isSupporter false sans date', () => {
    setSince(null);
    expect(component.isSupporter()).toBeFalse();
    expect(component.durationLabel()).toBe('');
  });

  it('isSupporter true avec date', () => {
    setSince(daysAgo(5));
    expect(component.isSupporter()).toBeTrue();
  });

  it('durée < 1 jour -> today', () => {
    setSince(new Date(Date.now() - 1000).toISOString());
    expect(component.durationLabel()).toBe('shared.supporterBadge.today');
  });

  it('durée en jours (< 30)', () => {
    setSince(daysAgo(10));
    expect(component.durationLabel()).toContain('shared.supporterBadge.days');
    expect(component.durationLabel()).toContain('"count":10');
  });

  it('durée en mois (< 12 mois)', () => {
    setSince(daysAgo(90));
    expect(component.durationLabel()).toContain('shared.supporterBadge.months');
    expect(component.durationLabel()).toContain('"count":3');
  });

  it('durée en années', () => {
    setSince(daysAgo(800));
    expect(component.durationLabel()).toContain('shared.supporterBadge.years');
    expect(component.durationLabel()).toContain('"count":2');
  });

  it('supporterTitle interpole la durée', () => {
    setSince(daysAgo(10));
    expect(component.supporterTitle()).toContain('shared.supporterBadge.title');
  });
});
