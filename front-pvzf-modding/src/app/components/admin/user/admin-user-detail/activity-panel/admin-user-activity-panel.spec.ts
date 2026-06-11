import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminUserActivityPanel } from './admin-user-activity-panel';
import { commonTestProviders } from '../../../../../../testing/test-setup';

describe('AdminUserActivityPanel', () => {
  function build(): { fixture: ComponentFixture<AdminUserActivityPanel>; c: AdminUserActivityPanel } {
    TestBed.configureTestingModule({
      imports: [AdminUserActivityPanel],
      providers: [...commonTestProviders()],
    });
    const fixture = TestBed.createComponent(AdminUserActivityPanel);
    fixture.componentRef.setInput('entries', []);
    return { fixture, c: fixture.componentInstance };
  }

  afterEach(() => TestBed.resetTestingModule());

  it('mappe statusClass sur les paliers HTTP', () => {
    const { c } = build();
    expect(c.statusClass(null)).toBe('status-pill-off');
    expect(c.statusClass(undefined)).toBe('status-pill-off');
    expect(c.statusClass(503)).toBe('status-pill-danger');
    expect(c.statusClass(404)).toBe('status-pill-warning');
    expect(c.statusClass(200)).toBe('');
  });

  it('methodClass préfixe la méthode (GET par défaut)', () => {
    const { c } = build();
    expect(c.methodClass('post')).toBe('m-POST');
    expect(c.methodClass(null)).toBe('m-GET');
    expect(c.methodClass(undefined)).toBe('m-GET');
  });
});
