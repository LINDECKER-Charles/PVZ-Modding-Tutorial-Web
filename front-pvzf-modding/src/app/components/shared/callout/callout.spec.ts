import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { CalloutComponent, CalloutMode } from './callout';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { CalloutVariant, getCalloutVariant } from '../../../models/tutorial/callout-catalog';

@Component({
  standalone: true,
  imports: [CalloutComponent],
  template: `<app-callout
    [variant]="variant()"
    [heading]="heading()"
    [bodyMarkdown]="body()"
    [mode]="mode()"
  />`,
})
class HostComponent {
  readonly variant = signal<string | CalloutVariant>('tip');
  readonly heading = signal<string | null>(null);
  readonly body = signal<string | null>(null);
  readonly mode = signal<CalloutMode>('rich');
}

describe('CalloutComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let md: jasmine.SpyObj<MarkdownService>;

  function cmp(): CalloutComponent {
    return fixture.debugElement.children[0].componentInstance;
  }

  beforeEach(async () => {
    md = jasmine.createSpyObj<MarkdownService>('MarkdownService', ['renderTrusted']);
    md.renderTrusted.and.callFake((s: string | null | undefined) => `<p>${s}</p>`);

    await TestBed.configureTestingModule({
      imports: [HostComponent, TranslateModule.forRoot()],
      providers: [{ provide: MarkdownService, useValue: md }],
    }).compileComponents();

    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('résout une variante par id', () => {
    expect(cmp()['entry']()).toEqual(getCalloutVariant('tip')!);
  });

  it('accepte une entrée de catalogue complète', () => {
    const variant = getCalloutVariant('lore')!;
    host.variant.set(variant);
    fixture.detectChanges();
    expect(cmp()['entry']()?.id).toBe('lore');
  });

  it('met entry à null pour un id hors allowlist', () => {
    host.variant.set('inexistant');
    fixture.detectChanges();
    expect(cmp()['entry']()).toBeNull();
  });

  it('mode rich montre la mascotte pour kind mascot', () => {
    host.variant.set('tip'); // kind mascot
    host.mode.set('rich');
    fixture.detectChanges();
    expect(cmp()['showMascot']()).toBeTrue();
    expect(cmp()['compact']()).toBeFalse();
  });

  it('mode compact masque la mascotte et le corps', () => {
    host.variant.set('tip');
    host.body.set('hello');
    host.mode.set('compact');
    fixture.detectChanges();
    expect(cmp()['compact']()).toBeTrue();
    expect(cmp()['showMascot']()).toBeFalse();
    expect(cmp()['bodyHtml']()).toBe('');
  });

  it('kind icon ne montre jamais la mascotte', () => {
    host.variant.set('note'); // kind icon
    fixture.detectChanges();
    expect(cmp()['showMascot']()).toBeFalse();
  });

  it('mascotSrc privilégie mascotImage puis icon', () => {
    host.variant.set('recap'); // a mascotImage distinct
    fixture.detectChanges();
    expect(cmp()['mascotSrc']()).toContain('mascotte-protips.png');

    host.variant.set('tip');
    fixture.detectChanges();
    expect(cmp()['mascotSrc']()).toContain('mascotte-protips.png');
  });

  it('rend le corps Markdown en mode rich', () => {
    host.body.set('**x**');
    fixture.detectChanges();
    expect(cmp()['bodyHtml']()).toBe('<p>**x**</p>');
    expect(md.renderTrusted).toHaveBeenCalledWith('**x**');
  });

  it('heading override : trim, vide -> null', () => {
    host.heading.set('  Titre  ');
    fixture.detectChanges();
    expect(cmp()['headingOverride']()).toBe('Titre');

    host.heading.set('   ');
    fixture.detectChanges();
    expect(cmp()['headingOverride']()).toBeNull();
  });

  it('styleVars injecte les variables de couleur de la variante', () => {
    host.variant.set('tip');
    fixture.detectChanges();
    const vars = cmp()['styleVars']();
    expect(vars['--co-accent']).toBe('var(--co-tip-accent)');
    expect(vars['--co-bg']).toBe('var(--co-tip-bg)');
    expect(vars['--co-border']).toBe('var(--co-tip-border)');
  });

  it('styleVars vide si aucune variante', () => {
    host.variant.set('inexistant');
    fixture.detectChanges();
    expect(cmp()['styleVars']()).toEqual({});
  });
});
