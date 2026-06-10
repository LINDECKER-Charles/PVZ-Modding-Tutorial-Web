import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { BlockLibraryComponent } from './block-library';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { CALLOUT_FAMILIES } from '../../../models/tutorial/callout-catalog';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('BlockLibraryComponent', () => {
  let fixture: ComponentFixture<BlockLibraryComponent>;
  let c: BlockLibraryComponent;

  beforeEach(async () => {
    const md = jasmine.createSpyObj<MarkdownService>('MarkdownService', ['render', 'renderTrusted']);
    md.render.and.returnValue('');
    md.renderTrusted.and.returnValue('');

    await TestBed.configureTestingModule({
      imports: [BlockLibraryComponent, TranslateModule.forRoot()],
      providers: [...commonTestProviders(), { provide: MarkdownService, useValue: md }],
    }).compileComponents();
    fixture = TestBed.createComponent(BlockLibraryComponent);
    c = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('groupe les variantes par famille', () => {
    expect(c['families'].map((f) => f.family)).toEqual([...CALLOUT_FAMILIES]);
    c['families'].forEach((f) => expect(f.variants.length).toBeGreaterThan(0));
  });

  it('mode rich par défaut, setMode bascule', () => {
    expect(c['mode']()).toBe('rich');
    c['setMode']('compact');
    expect(c['mode']()).toBe('compact');
  });
});
