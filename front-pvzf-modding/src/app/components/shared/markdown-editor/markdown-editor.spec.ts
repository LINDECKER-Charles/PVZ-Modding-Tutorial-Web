import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl } from '@angular/forms';
import { TranslateModule } from '@ngx-translate/core';

import { MarkdownEditorComponent } from './markdown-editor';

describe('MarkdownEditorComponent', () => {
  let fixture: ComponentFixture<MarkdownEditorComponent>;
  let component: MarkdownEditorComponent;
  let control: FormControl<string>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MarkdownEditorComponent, TranslateModule.forRoot()],
    }).compileComponents();

    fixture = TestBed.createComponent(MarkdownEditorComponent);
    component = fixture.componentInstance;
    control = new FormControl('', { nonNullable: true });
    component.control = control;
    component.maxLength = 100;
    fixture.detectChanges();
  });

  function textarea(): HTMLTextAreaElement {
    return fixture.nativeElement.querySelector('textarea.md-textarea');
  }

  function tool(index: number): HTMLButtonElement {
    return fixture.nativeElement.querySelectorAll('.md-tool')[index] as HTMLButtonElement;
  }

  /** Positionne la valeur + la sélection sur le textarea avant une action toolbar. */
  function select(value: string, start: number, end: number): void {
    control.setValue(value);
    fixture.detectChanges();
    const ta = textarea();
    ta.setSelectionRange(start, end);
  }

  it('crée le composant', () => {
    expect(component).toBeTruthy();
  });

  it('enveloppe la sélection en gras (action + sélection préservée)', () => {
    select('hello world', 0, 5);
    tool(0).click(); // Gras

    expect(control.value).toBe('**hello** world');
  });

  it('enveloppe la sélection en italique', () => {
    select('abc', 0, 3);
    tool(1).click(); // Italique

    expect(control.value).toBe('*abc*');
  });

  it('préfixe la ligne courante avec un titre', () => {
    select('Titre', 0, 0);
    tool(2).click(); // Titre

    expect(control.value).toBe('## Titre');
  });

  it('préfixe une liste numérotée sur plusieurs lignes', () => {
    const text = 'un\ndeux';
    select(text, 0, text.length);
    tool(7).click(); // Liste numérotée

    expect(control.value).toBe('1. un\n2. deux');
  });

  it('insère un modèle quand le contenu est vide', () => {
    const templateBtn = fixture.nativeElement.querySelector('.md-template-btn') as HTMLButtonElement;
    templateBtn.click();

    expect(control.value).toContain('## Contexte');
  });

  it('bascule en mode aperçu', () => {
    const previewTab = fixture.nativeElement.querySelectorAll('.md-tab')[1] as HTMLButtonElement;
    previewTab.click();
    fixture.detectChanges();

    expect((component as any).mode()).toBe('preview');
  });

  it("rend l'aperçu HTML à partir du markdown saisi", async () => {
    await Promise.resolve(); // laisse le queueMicrotask(bindControl) brancher le miroir signal
    control.setValue('# Titre\n\ntexte **gras**');
    fixture.detectChanges();

    const preview = fixture.nativeElement.querySelector('.md-preview') as HTMLElement;
    expect(preview.querySelector('h1')?.textContent).toContain('Titre');
    expect(preview.querySelector('strong')?.textContent).toBe('gras');
  });

  it('applique un raccourci clavier Ctrl+B', () => {
    select('x', 0, 1);
    const ta = textarea();
    ta.dispatchEvent(new KeyboardEvent('keydown', { key: 'b', ctrlKey: true, bubbles: true, cancelable: true }));

    expect(control.value).toBe('**x**');
  });
});
