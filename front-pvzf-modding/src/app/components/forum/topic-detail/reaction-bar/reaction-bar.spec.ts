import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ReactionBarComponent } from './reaction-bar';
import { ReactionService } from '../../../../services/request/forum/reaction.service';
import { AuthService } from '../../../../services/request/auth.service';
import { ToastService } from '../../../../services/toaster/toast.service';
import { commonTestProviders } from '../../../../../testing/test-setup';

describe('ReactionBarComponent', () => {
  let fixture: ComponentFixture<ReactionBarComponent>;
  let component: ReactionBarComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ReactionBarComponent],
      providers: [
        ...commonTestProviders(),
        { provide: ReactionService, useValue: { toggle: () => of(undefined) } },
        { provide: AuthService, useValue: { isLogged: () => true } },
        { provide: ToastService, useValue: { warning: () => {}, error: () => {}, success: () => {} } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ReactionBarComponent);
    component = fixture.componentInstance;
    component.target = 'topic';
    component.targetId = 1;
  });

  it('crée le composant', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('mappe chaque réaction sur une icône custom et agrège les compteurs', () => {
    component.reactions = [{ type: 'thumbs_up', count: 3, reactedByMe: true }];
    fixture.detectChanges();

    const views = (component as any).views() as Array<{
      type: string;
      icon: string;
      count: number;
      reactedByMe: boolean;
    }>;

    const thumbs = views.find((v) => v.type === 'thumbs_up')!;
    expect(thumbs.icon).toBe('assets/pvzf/sun.png');
    expect(thumbs.count).toBe(3);
    expect(thumbs.reactedByMe).toBeTrue();

    // Les types non renvoyés par l'API restent à zéro mais conservent leur icône.
    const heart = views.find((v) => v.type === 'heart')!;
    expect(heart.icon).toBe('assets/pvzf/plant.png');
    expect(heart.count).toBe(0);
  });

  it("rend des <img> décoratifs (alt vide) au lieu d'emojis", () => {
    component.reactions = [];
    fixture.detectChanges();

    const icons = fixture.nativeElement.querySelectorAll('img.reaction-icon') as NodeListOf<HTMLImageElement>;
    expect(icons.length).toBe(6);
    expect(icons[0].getAttribute('alt')).toBe('');
    expect(icons[0].getAttribute('src')).toContain('sun.png');
  });
});
