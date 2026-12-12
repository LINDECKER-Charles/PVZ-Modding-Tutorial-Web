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
    // thumbs_up/thumbs_down sont désormais des votes (PP-F2), absents de la barre emoji.
    component.reactions = [{ type: 'heart', count: 3, reactedByMe: true }];
    fixture.detectChanges();

    const views = component['views']() as Array<{
      type: string;
      icon: string;
      count: number;
      reactedByMe: boolean;
    }>;

    const heart = views.find((v) => v.type === 'heart')!;
    expect(heart.icon).toBe('assets/pvzf/plant.png');
    expect(heart.count).toBe(3);
    expect(heart.reactedByMe).toBeTrue();

    // Les types non renvoyés par l'API restent à zéro mais conservent leur icône.
    const tada = views.find((v) => v.type === 'tada')!;
    expect(tada.icon).toBe('assets/pvzf/golden-bean.png');
    expect(tada.count).toBe(0);

    // Les votes ne figurent plus parmi les réactions emoji.
    expect(views.find((v) => v.type === 'thumbs_up')).toBeUndefined();
    expect(views.find((v) => v.type === 'thumbs_down')).toBeUndefined();
  });

  it('nom accessible = libellé + compteur visible, sans aria-label (axe label-content-name-mismatch)', () => {
    component.reactions = [{ type: 'heart', count: 1, reactedByMe: false }];
    fixture.detectChanges();

    const chip = fixture.nativeElement.querySelector('.reaction-chip') as HTMLButtonElement;
    expect(chip.hasAttribute('aria-label')).toBeFalse();
    expect(chip.querySelector('.sr-only')?.textContent?.trim()).toBeTruthy();
    expect(chip.querySelector('.reaction-count')?.textContent?.trim()).toBe('1');
  });

  it("rend des <img> décoratifs (alt vide) au lieu d'emojis", () => {
    component.reactions = [];
    fixture.detectChanges();

    const icons = fixture.nativeElement.querySelectorAll('img.reaction-icon') as NodeListOf<HTMLImageElement>;
    expect(icons.length).toBe(5);
    expect(icons[0].getAttribute('alt')).toBe('');
    expect(icons[0].getAttribute('src')).toContain('plant.png');
  });
});
