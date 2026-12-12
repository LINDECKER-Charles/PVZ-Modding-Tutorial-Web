import { Component, PLATFORM_ID, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';

import { InnerHtmlDirective } from './inner-html.directive';

@Component({
  imports: [InnerHtmlDirective],
  template: `<div [appInnerHtml]="html()"></div>`,
})
class HostComponent {
  readonly html = signal<string | SafeHtml | null>('<p>serveur <strong>rendu</strong></p>');
}

describe('InnerHtmlDirective', () => {
  function create(platform: 'browser' | 'server' = 'browser'): ComponentFixture<HostComponent> {
    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [{ provide: PLATFORM_ID, useValue: platform }],
    });
    return TestBed.createComponent(HostComponent);
  }

  const hostDiv = (f: ComponentFixture<HostComponent>): HTMLElement => f.nativeElement.querySelector('div');

  afterEach(() => TestBed.resetTestingModule());

  it('écrit le HTML sur un hôte vide', () => {
    const f = create();
    f.detectChanges();
    expect(hostDiv(f).innerHTML).toBe('<p>serveur <strong>rendu</strong></p>');
  });

  it('garde les nœuds rendus par le serveur quand le HTML est identique', () => {
    const f = create();
    hostDiv(f).innerHTML = '<p>serveur <strong>rendu</strong></p>';
    const serverNode = hostDiv(f).firstChild;
    f.detectChanges();
    expect(hostDiv(f).firstChild).toBe(serverNode);
  });

  it('remplace le DOM serveur dès qu il diffère', () => {
    const f = create();
    hostDiv(f).innerHTML = '<p>ancien</p>';
    const serverNode = hostDiv(f).firstChild;
    f.detectChanges();
    expect(hostDiv(f).firstChild).not.toBe(serverNode);
    expect(hostDiv(f).innerHTML).toBe('<p>serveur <strong>rendu</strong></p>');
  });

  it('écrit toujours hors navigateur', () => {
    const f = create('server');
    hostDiv(f).innerHTML = '<p>serveur <strong>rendu</strong></p>';
    const serverNode = hostDiv(f).firstChild;
    f.detectChanges();
    expect(hostDiv(f).firstChild).not.toBe(serverNode);
  });

  it('écrit chaque changement après le premier', () => {
    const f = create();
    hostDiv(f).innerHTML = '<p>serveur <strong>rendu</strong></p>';
    f.detectChanges();
    f.componentInstance.html.set('<p>suivant</p>');
    f.detectChanges();
    expect(hostDiv(f).innerHTML).toBe('<p>suivant</p>');
    f.componentInstance.html.set(null);
    f.detectChanges();
    expect(hostDiv(f).innerHTML).toBe('');
  });

  it('assainit une chaîne comme [innerHTML]', () => {
    const f = create();
    f.componentInstance.html.set('<p onclick="alert(1)">ok</p><script>alert(1)</script>');
    f.detectChanges();
    expect(hostDiv(f).innerHTML).toBe('<p>ok</p>');
  });

  it('déballe un SafeHtml sans le réassainir', () => {
    const f = create();
    const trusted = TestBed.inject(DomSanitizer).bypassSecurityTrustHtml('<img src="a.png" loading="lazy">');
    f.componentInstance.html.set(trusted);
    f.detectChanges();
    expect(hostDiv(f).innerHTML).toBe('<img src="a.png" loading="lazy">');
  });
});
