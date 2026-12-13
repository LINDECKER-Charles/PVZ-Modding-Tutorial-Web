import { ApplicationRef, PLATFORM_ID } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';

import { SsrTransferWindow } from './ssr-transfer-window';

describe('SsrTransferWindow', () => {
  function create(platform: 'browser' | 'server', serverRendered: boolean): SsrTransferWindow {
    TestBed.configureTestingModule({
      providers: [
        { provide: PLATFORM_ID, useValue: platform },
        { provide: DOCUMENT, useValue: { querySelector: () => (serverRendered ? {} : null) } },
      ],
    });
    return TestBed.inject(SsrTransferWindow);
  }

  afterEach(() => TestBed.resetTestingModule());

  it('page rendue côté serveur : ouverte jusqu à la première stabilité de l application', async () => {
    const window = create('browser', true);
    expect(window.isOpen()).toBeTrue();
    window.closeWhenStable();
    await TestBed.inject(ApplicationRef).whenStable();
    await Promise.resolve();
    expect(window.isOpen()).toBeFalse();
  });

  it('page rendue côté client : jamais ouverte', () => {
    expect(create('browser', false).isOpen()).toBeFalse();
  });

  it('serveur : jamais ouverte', () => {
    expect(create('server', true).isOpen()).toBeFalse();
  });
});
