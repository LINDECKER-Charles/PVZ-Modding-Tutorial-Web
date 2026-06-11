import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

import { BlockPaletteComponent, PaletteItem, buildPaletteGroups } from './block-palette';

describe('BlockPaletteComponent', () => {
  let fixture: ComponentFixture<BlockPaletteComponent>;
  let component: BlockPaletteComponent;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [BlockPaletteComponent, TranslateModule.forRoot()],
      providers: [provideZonelessChangeDetection()],
    });
    fixture = TestBed.createComponent(BlockPaletteComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
  });

  describe('buildPaletteGroups', () => {
    it('regroupe blocs de base ET variantes de callout par famille', () => {
      const groups = buildPaletteGroups();
      expect(groups.length).toBeGreaterThan(0);
      const items = groups.flatMap((g) => g.items);
      expect(items.some((i) => i.kind === 'block')).toBeTrue();
      expect(items.some((i) => i.kind === 'callout')).toBeTrue();
      // Aucune famille vide n'est émise.
      expect(groups.every((g) => g.items.length > 0)).toBeTrue();
      // Les callouts produisent tous un bloc 'callout' avec leur variante.
      expect(items.filter((i) => i.kind === 'callout').every((i) => i.blockType === 'callout' && !!i.variant)).toBeTrue();
    });

    it('Structure contient markdown/code ; Media contient les blocs média', () => {
      const groups = buildPaletteGroups();
      const structure = groups.find((g) => g.family === 'Structure')!;
      expect(structure.items.map((i) => i.id)).toContain('block:markdown');
      expect(structure.items.map((i) => i.id)).toContain('block:code');
      const media = groups.find((g) => g.family === 'Media')!;
      for (const id of ['block:video', 'block:image', 'block:gallery', 'block:compare']) {
        expect(media.items.map((i) => i.id)).toContain(id);
      }
    });
  });

  describe('accordéon de familles', () => {
    it('toggleFamily ouvre/ferme une famille ; isFamilyOpen reflète l état', () => {
      const fam = component['paletteGroups'][0].family;
      expect(component['isFamilyOpen'](fam)).toBeTrue(); // toutes ouvertes par défaut
      component['toggleFamily'](fam);
      expect(component['isFamilyOpen'](fam)).toBeFalse();
      component['toggleFamily'](fam);
      expect(component['isFamilyOpen'](fam)).toBeTrue();
    });
  });

  describe('drawer (mobile)', () => {
    it('toggleDrawer bascule l état du drawer', () => {
      expect(component.drawerOpen()).toBeFalse();
      component.toggleDrawer();
      expect(component.drawerOpen()).toBeTrue();
      component.toggleDrawer();
      expect(component.drawerOpen()).toBeFalse();
    });

    it('closeDrawer referme sans basculer', () => {
      component.toggleDrawer();
      component.closeDrawer();
      expect(component.drawerOpen()).toBeFalse();
      component.closeDrawer();
      expect(component.drawerOpen()).toBeFalse();
    });

    it('Echap referme le drawer palette ouvert (a11y)', () => {
      component.drawerOpen.set(true);
      component['onEscape']();
      expect(component.drawerOpen()).toBeFalse();
    });

    it('Echap ne fait rien si le drawer est déjà fermé', () => {
      expect(component.drawerOpen()).toBeFalse();
      component['onEscape']();
      expect(component.drawerOpen()).toBeFalse();
    });
  });

  describe('insertion au clic', () => {
    it('émet insert avec l item et referme le drawer', () => {
      const emitted: PaletteItem[] = [];
      component.insert.subscribe((item) => emitted.push(item));
      component.drawerOpen.set(true);

      const item = component['paletteGroups'][0].items[0];
      component['onItemActivate'](item);

      expect(emitted).toEqual([item]);
      expect(component.drawerOpen()).toBeFalse();
    });

    it('rend un item par entrée de palette (familles ouvertes)', () => {
      const rendered = fixture.nativeElement.querySelectorAll('button.pal-item');
      const total = component['paletteGroups'].reduce((sum, g) => sum + g.items.length, 0);
      expect(rendered.length).toBe(total);
    });
  });
});
