import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';

import { CategoryLabelPipe } from './category-label.pipe';
import { commonTestProviders } from '../../testing/test-setup';

@Component({
  imports: [CategoryLabelPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span>{{ name() | categoryLabel: slug() }}</span>`,
})
class HostComponent {
  readonly name = input<string | null>('Entraide');
  readonly slug = input<string | null>('entraide');
}

describe('CategoryLabelPipe', () => {
  function render(name: string | null, slug: string | null): HTMLElement {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.componentRef.setInput('name', name);
    fixture.componentRef.setInput('slug', slug);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { categories: { entraide: 'Help' } });
    translate.use('en');
  });

  afterEach(() => TestBed.resetTestingModule());

  it('traduit le nom par le slug (catalogue categories.<slug>)', () => {
    expect(render('Entraide', 'entraide').textContent?.trim()).toBe('Help');
  });

  it('catégorie absente des catalogues : nom stocké en base', () => {
    expect(render('Modding', 'modding').textContent?.trim()).toBe('Modding');
  });

  it('sans slug (ancien DTO) : nom tel quel', () => {
    expect(render('Entraide', null).textContent?.trim()).toBe('Entraide');
  });
});
