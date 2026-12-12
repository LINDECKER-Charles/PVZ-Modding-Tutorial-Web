import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { CodeBlockComponent } from './code-block';
import { MarkdownService } from '../../../services/forum/markdown.service';

@Component({
  standalone: true,
  imports: [CodeBlockComponent],
  template: `<app-code-block [code]="code()" [language]="language()" [fileName]="fileName()" />`,
})
class HostComponent {
  readonly code = signal('const x = 1;');
  readonly language = signal<string | null>('ts');
  readonly fileName = signal<string | null>(null);
}

describe('CodeBlockComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let md: jasmine.SpyObj<MarkdownService>;

  function cmp(): CodeBlockComponent {
    return fixture.debugElement.children[0].componentInstance;
  }

  beforeEach(async () => {
    md = jasmine.createSpyObj<MarkdownService>('MarkdownService', ['highlightCode']);
    md.highlightCode.and.callFake((c: string, lang: string) => `[${lang}]${c}`);

    await TestBed.configureTestingModule({
      imports: [HostComponent, TranslateModule.forRoot()],
      providers: [{ provide: MarkdownService, useValue: md }],
    }).compileComponents();

    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('langue par défaut plaintext quand absente', () => {
    host.language.set(null);
    fixture.detectChanges();
    expect(cmp()['lang']()).toBe('plaintext');
  });

  it('expose la langue fournie + délègue la coloration', () => {
    expect(cmp()['lang']()).toBe('ts');
    expect(cmp()['highlighted']()).toBe('[ts]const x = 1;');
    expect(md.highlightCode).toHaveBeenCalledWith('const x = 1;', 'ts');
  });

  function setClipboard(value: unknown): () => void {
    const had = Object.prototype.hasOwnProperty.call(navigator, 'clipboard');
    const original = Object.getOwnPropertyDescriptor(Navigator.prototype, 'clipboard')
      ?? Object.getOwnPropertyDescriptor(navigator, 'clipboard');
    Object.defineProperty(navigator, 'clipboard', { value, configurable: true });
    return () => {
      if (had && original) {
        Object.defineProperty(navigator, 'clipboard', original);
      } else {
        delete (navigator as { clipboard?: Clipboard }).clipboard;
      }
    };
  }

  it('copy : clipboard absent -> message non supporté', async () => {
    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
    const restore = setClipboard(undefined);
    try {
      await cmp()['copy']();
      expect(cmp()['copyStatus']()).toBe('shared.codeBlock.copyUnsupported');
      expect(cmp()['copied']()).toBeFalse();
    } finally {
      restore();
    }
  });

  it('copy : succès -> copied + statut', async () => {
    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
    const writeText = jasmine.createSpy('writeText').and.resolveTo();
    const restore = setClipboard({ writeText });
    try {
      await cmp()['copy']();
      expect(writeText).toHaveBeenCalledWith('const x = 1;');
      expect(cmp()['copied']()).toBeTrue();
      expect(cmp()['copyStatus']()).toBe('shared.codeBlock.copiedStatus');
    } finally {
      restore();
    }
  });

  it('copy : échec d\'écriture -> message d\'erreur', async () => {
    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
    const restore = setClipboard({ writeText: () => Promise.reject(new Error('no')) });
    try {
      await cmp()['copy']();
      expect(cmp()['copyStatus']()).toBe('shared.codeBlock.copyFailed');
      expect(cmp()['copied']()).toBeFalse();
    } finally {
      restore();
    }
  });
});
