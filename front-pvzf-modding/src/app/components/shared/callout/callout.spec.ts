import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { CalloutComponent, CalloutMode } from './callout';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { getCalloutVariant } from '../../../models/tutorial/callout-catalog';

@Component({
  standalone: true,
  imports: [CalloutComponent],
  template: `<app-callout
    [variant]="variant"
    [heading]="heading"
    [bodyMarkdown]="body"
    [mode]="mode"
  />`,
})
class HostComponent {
  variant: string = 'tip';
  heading: string | null = null;
  body: string | null = null;
  mode: CalloutMode = 'rich';
}

describe('CalloutComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let md: jasmine.SpyObj<MarkdownService>;

  function cmp(): CalloutComponent {
    return fixture.debugElement.children[0].componentInstance;
  }

  beforeEach(async () => {
    md = jasmine.createSpyObj<MarkdownService>('MarkdownService', ['render']);
    md.render.and.callFake((s: string | null | undefined) => `<p>${s}</p>`);

    await TestBed.configureTestingModule({
      imports: [HostComponent, TranslateModule.forRoot()],
      providers: [{ provide: MarkdownService, useValue: md }],
    }).compileComponents();

    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('résout une variante par id', () => {
    expect((cmp() as any).entry()).toEqual(getCalloutVariant('tip')!);
  });

  it('accepte une entrée de catalogue complète', () => {
    const variant = getCalloutVariant('lore')!;
    host.variant = variant as any;
    fixture.detectChanges();
    expect((cmp() as any).entry()?.id).toBe('lore');
  });

  it('met entry à null pour un id hors allowlist', () => {
    host.variant = 'inexistant';
    fixture.detectChanges();
    expect((cmp() as any).entry()).toBeNull();
  });

  it('mode rich montre la mascotte pour kind mascot', () => {
    host.variant = 'tip'; // kind mascot
    host.mode = 'rich';
    fixture.detectChanges();
    expect((cmp() as any).showMascot()).toBeTrue();
    expect((cmp() as any).compact()).toBeFalse();
  });

  it('mode compact masque la mascotte et le corps', () => {
    host.variant = 'tip';
    host.body = 'hello';
    host.mode = 'compact';
    fixture.detectChanges();
    expect((cmp() as any).compact()).toBeTrue();
    expect((cmp() as any).showMascot()).toBeFalse();
    expect((cmp() as any).bodyHtml()).toBe('');
  });

  it('kind icon ne montre jamais la mascotte', () => {
    host.variant = 'note'; // kind icon
    fixture.detectChanges();
    expect((cmp() as any).showMascot()).toBeFalse();
  });

  it('mascotSrc privilégie mascotImage puis icon', () => {
    host.variant = 'recap'; // a mascotImage distinct
    fixture.detectChanges();
    expect((cmp() as any).mascotSrc()).toContain('mascotte-protips.png');

    host.variant = 'tip';
    fixture.detectChanges();
    expect((cmp() as any).mascotSrc()).toContain('mascotte-protips.png');
  });

  it('rend le corps Markdown en mode rich', () => {
    host.body = '**x**';
    fixture.detectChanges();
    expect((cmp() as any).bodyHtml()).toBe('<p>**x**</p>');
    expect(md.render).toHaveBeenCalledWith('**x**');
  });

  it('heading override : trim, vide -> null', () => {
    host.heading = '  Titre  ';
    fixture.detectChanges();
    expect((cmp() as any).headingOverride()).toBe('Titre');

    host.heading = '   ';
    fixture.detectChanges();
    expect((cmp() as any).headingOverride()).toBeNull();
  });

  it('styleVars injecte les variables de couleur de la variante', () => {
    host.variant = 'tip';
    fixture.detectChanges();
    const vars = (cmp() as any).styleVars();
    expect(vars['--co-accent']).toBe('var(--co-tip-accent)');
    expect(vars['--co-bg']).toBe('var(--co-tip-bg)');
    expect(vars['--co-border']).toBe('var(--co-tip-border)');
  });

  it('styleVars vide si aucune variante', () => {
    host.variant = 'inexistant';
    fixture.detectChanges();
    expect((cmp() as any).styleVars()).toEqual({});
  });
});
