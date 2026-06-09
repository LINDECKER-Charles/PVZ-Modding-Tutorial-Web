import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { TopicCardComponent } from './topic-card';
import { LanguageService } from '../../../services/core/language';
import { TopicListItem } from '../../../models/forum/forum.model';

function makeTopic(overrides: Partial<TopicListItem> = {}): TopicListItem {
  return {
    id: 1,
    slug: 'sunpea-double-sun',
    title: 'SunPea drops double sun',
    type: 'question',
    excerpt: 'My hybrid fires twice sometimes.',
    author: { id: 7, slug: 'modderx', username: 'ModderX', role: 'MODDER' },
    categoryName: 'Fusion logic',
    tags: ['bepinex', 'sun'],
    commentCount: 4,
    reactionCount: 9,
    isPinned: false,
    isLocked: false,
    isResolved: false,
    createdAt: '2026-06-01T10:00:00Z',
    language: 'en',
    score: 12,
    ...overrides,
  };
}

describe('TopicCardComponent', () => {
  let fixture: ComponentFixture<TopicCardComponent>;
  let component: TopicCardComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TopicCardComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        { provide: LanguageService, useValue: { current: () => 'en' } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(TopicCardComponent);
    component = fixture.componentInstance;
  });

  function render(topic: TopicListItem): HTMLElement {
    component.topic = topic;
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('crée le composant', () => {
    render(makeTopic());
    expect(component).toBeTruthy();
  });

  it('affiche le score, les compteurs et le drapeau de langue', () => {
    const el = render(makeTopic({ language: 'fr-FR', score: 12 }));

    expect(el.querySelector('.counter-vote .counter-value')?.textContent?.trim()).toBe('12');
    expect(el.querySelector('.lang-flag')?.textContent?.trim()).toBe('FR');
  });

  it('masque le compteur de vues quand viewCount est absent', () => {
    const el = render(makeTopic({ viewCount: undefined }));
    expect(el.querySelector('.counter-views')).toBeNull();
  });

  it('affiche le compteur de vues quand viewCount est fourni (même 0)', () => {
    const el = render(makeTopic({ viewCount: 0 }));
    const views = el.querySelector('.counter-views .counter-value');
    expect(views?.textContent?.trim()).toBe('0');
  });

  it('marque l\'upvote comme « mine » uniquement pour myVote === 1', () => {
    expect(render(makeTopic({ myVote: 1 })).querySelector('.counter-vote.is-mine')).not.toBeNull();
    expect(render(makeTopic({ myVote: -1 })).querySelector('.counter-vote.is-mine')).toBeNull();
    expect(render(makeTopic({ myVote: null })).querySelector('.counter-vote.is-mine')).toBeNull();
  });

  it('affiche le badge Hot seulement quand isHot est vrai', () => {
    expect(render(makeTopic({ isHot: true })).querySelector('.state-hot')).not.toBeNull();
    expect(render(makeTopic({ isHot: false })).querySelector('.state-hot')).toBeNull();
    expect(render(makeTopic({ isHot: undefined })).querySelector('.state-hot')).toBeNull();
  });

  it('affiche les badges d\'état pinned / locked / resolved', () => {
    const el = render(makeTopic({ isPinned: true, isLocked: true, isResolved: true }));
    expect(el.querySelector('.state-pinned')).not.toBeNull();
    expect(el.querySelector('.state-locked')).not.toBeNull();
    expect(el.querySelector('.state-resolved')).not.toBeNull();
  });

  it('garde l\'upvote en lecture seule (désactivé) par défaut', () => {
    const el = render(makeTopic());
    const btn = el.querySelector('.counter-vote') as HTMLButtonElement;
    expect(btn.disabled).toBeTrue();
  });

  it('émet voteClick quand l\'upvote est interactif', () => {
    const topic = makeTopic();
    component.topic = topic;
    component.interactiveVote = true;
    fixture.detectChanges();

    let emitted: TopicListItem | undefined;
    component.voteClick.subscribe((t) => (emitted = t));

    const btn = (fixture.nativeElement as HTMLElement).querySelector('.counter-vote') as HTMLButtonElement;
    btn.click();

    expect(emitted).toBe(topic);
  });

  it('émet tagClick au clic sur un tag interactif', () => {
    component.topic = makeTopic({ tags: ['sun'] });
    fixture.detectChanges();

    let emitted: string | undefined;
    component.tagClick.subscribe((t) => (emitted = t));

    const chip = (fixture.nativeElement as HTMLElement).querySelector('.tag-chip') as HTMLButtonElement;
    chip.click();

    expect(emitted).toBe('sun');
  });
});
