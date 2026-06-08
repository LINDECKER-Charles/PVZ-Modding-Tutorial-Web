import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { siteConfig } from './site.config';
import { commonTestProviders } from '../testing/test-setup';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [...commonTestProviders()],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('exposes the configured site name as title', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance['title']()).toBe(siteConfig.name);
  });
});
