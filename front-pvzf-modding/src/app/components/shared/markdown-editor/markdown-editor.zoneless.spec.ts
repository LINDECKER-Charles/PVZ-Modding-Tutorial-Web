import { Component, provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { TranslateModule } from '@ngx-translate/core';

import { MarkdownEditorComponent } from './markdown-editor';

/**
 * Régression zoneless : l'app tourne en `provideZonelessChangeDetection`, mais la
 * cible `test` charge zone.js — un spec zonefull standard ne reproduit donc PAS
 * le bug. Ici on force le zoneless ET on passe `control` via binding de template
 * (timing réel de l'@Input) pour garantir que le miroir signal de l'éditeur suit
 * bien le `FormControl`. Avant le fix (souscription via `queueMicrotask` du
 * constructeur), `this.control` était indéfini au moment du microtask natif et
 * l'aperçu restait vide.
 */
@Component({
  standalone: true,
  imports: [MarkdownEditorComponent, ReactiveFormsModule],
  template: `<app-markdown-editor [control]="ctrl"></app-markdown-editor>`,
})
class HostComponent {
  readonly ctrl = new FormControl('', { nonNullable: true });
}

describe('MarkdownEditorComponent (zoneless)', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HostComponent, TranslateModule.forRoot()],
      providers: [provideZonelessChangeDetection()],
    }).compileComponents();

    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
  });

  it("alimente le compteur et l'aperçu quand le control change", async () => {
    host.ctrl.setValue('# Titre\n\n**gras**');
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();

    const count = fixture.nativeElement.querySelector('.md-count') as HTMLElement;
    const preview = fixture.nativeElement.querySelector('.md-preview') as HTMLElement;

    expect(count.textContent?.trim().startsWith('0 ')).toBeFalse();
    expect(preview.querySelector('h1')?.textContent).toContain('Titre');
    expect(preview.querySelector('strong')?.textContent).toBe('gras');
  });
});
