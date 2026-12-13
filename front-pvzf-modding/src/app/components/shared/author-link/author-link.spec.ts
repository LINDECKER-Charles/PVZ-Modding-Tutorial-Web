import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { AuthorLinkComponent } from './author-link';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('AuthorLinkComponent', () => {
  let fixture: ComponentFixture<AuthorLinkComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AuthorLinkComponent, TranslateModule.forRoot()],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(AuthorLinkComponent);
    fixture.componentRef.setInput('slug', 'jane-doe');
    fixture.componentRef.setInput('username', 'Jane');
  });

  function link(): HTMLAnchorElement {
    return fixture.nativeElement.querySelector('a.author-link') as HTMLAnchorElement;
  }

  it('pseudo visible : nom accessible = pseudo, sans aria-label (axe label-content-name-mismatch)', () => {
    fixture.detectChanges();
    expect(link().getAttribute('aria-label')).toBeNull();
    expect(link().querySelector('.author-link-name')?.textContent?.trim()).toBe('Jane');
  });

  it('transmet hasAvatar=false à l avatar : aucune requête de photo', () => {
    fixture.componentRef.setInput('hasAvatar', false);
    fixture.detectChanges();
    expect(link().querySelector('img')).toBeNull();
    expect(link().querySelector('.avatar-letter')?.textContent?.trim()).toBe('J');
  });

  it('avatar seul : aria-label porte le nom du profil cible', () => {
    fixture.componentRef.setInput('showName', false);
    fixture.detectChanges();
    expect(link().querySelector('.author-link-name')).toBeNull();
    expect(link().getAttribute('aria-label')).toBeTruthy();
  });
});
