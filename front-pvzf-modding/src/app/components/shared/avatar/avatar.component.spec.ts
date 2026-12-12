import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AvatarComponent } from './avatar.component';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('AvatarComponent (logic)', () => {
  let fixture: ComponentFixture<AvatarComponent>;
  let c: AvatarComponent;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [AvatarComponent],
      providers: [...commonTestProviders()],
    });
    fixture = TestBed.createComponent(AvatarComponent);
    c = fixture.componentInstance;
  });

  afterEach(() => TestBed.resetTestingModule());

  function setInputs(inputs: Record<string, unknown>): void {
    for (const [k, v] of Object.entries(inputs)) fixture.componentRef.setInput(k, v);
    fixture.detectChanges();
  }

  it('src null sans slug => fallback initiale', () => {
    setInputs({ slug: null, username: 'Bob' });
    expect(c.src()).toBeNull();
    expect(c.showImage()).toBeFalse();
    expect(c.initial()).toBe('B');
  });

  it('src résolu depuis le slug => image affichée', () => {
    setInputs({ slug: 'bob' });
    expect(c.src()).toContain('/api/user/public/bob/pdp');
    expect(c.showImage()).toBeTrue();
  });

  it('onError bascule sur le fallback', () => {
    setInputs({ slug: 'bob' });
    expect(c.showImage()).toBeTrue();
    c['onError']();
    expect(c.showImage()).toBeFalse();
  });

  it('hasAvatar=false : initiale sans aucune requête (pas de 404 console)', () => {
    setInputs({ slug: 'bob', username: 'Bob', hasAvatar: false, srcset: true });
    expect(c.src()).toBeNull();
    expect(c.srcsetValue()).toBeNull();
    expect(c.showImage()).toBeFalse();
    expect((fixture.nativeElement as HTMLElement).querySelector('img, source')).toBeNull();
  });

  it('hasAvatar inconnu ou vrai : image tentée', () => {
    setInputs({ slug: 'bob' });
    expect(c.showImage()).toBeTrue();
    setInputs({ hasAvatar: true });
    expect(c.showImage()).toBeTrue();
  });

  it('un échec ne masque que l image fautive : un autre membre retente la sienne', () => {
    setInputs({ slug: 'bob' });
    c['onError']();
    expect(c.showImage()).toBeFalse();
    setInputs({ slug: 'alice' });
    expect(c.showImage()).toBeTrue();
  });

  it('srcsetValue actif uniquement quand srcset=true et slug présent', () => {
    setInputs({ slug: 'bob', srcset: false });
    expect(c.srcsetValue()).toBeNull();
    setInputs({ srcset: true });
    expect(c.srcsetValue()).toContain('?w=32 32w');
    setInputs({ slug: null });
    expect(c.srcsetValue()).toBeNull();
  });

  it('sizesAttr borné au max des variantes', () => {
    setInputs({ size: 1000 });
    expect(c.sizesAttr()).toBe('256px');
    setInputs({ size: 40 });
    expect(c.sizesAttr()).toBe('40px');
  });

  it('initial : majuscule du nom, slug en repli, ? sinon', () => {
    setInputs({ username: 'alice' });
    expect(c.initial()).toBe('A');
    setInputs({ username: null, slug: 'zed' });
    expect(c.initial()).toBe('Z');
    setInputs({ username: '  ', slug: null });
    expect(c.initial()).toBe('?');
  });

  it('fallbackColor déterministe et stable par nom', () => {
    setInputs({ username: 'Bob' });
    const first = c.fallbackColor();
    expect(first).toMatch(/^hsl\(/);
    setInputs({ username: 'Bob' });
    expect(c.fallbackColor()).toBe(first);
    setInputs({ username: '', slug: '' });
    expect(c.fallbackColor()).toBe('var(--gradient-accent)');
  });
});
