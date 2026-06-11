/**
 * Palette de création visuelle (#12) de l'éditeur de leçon : familles
 * regroupant les blocs de base ET les variantes de callout.
 *
 * Aside persistant sur desktop, drawer modal sur écran étroit. Les items
 * s'insèrent au clic (output `insert`) ou par drag vers le canvas/la queue
 * (drop lists du parent passées via `connectedTo`).
 */
import {
  ChangeDetectionStrategy,
  Component,
  HostListener,
  input,
  output,
  signal,
} from '@angular/core';
import { CdkDropList, DragDropModule } from '@angular/cdk/drag-drop';
import { TranslateModule } from '@ngx-translate/core';

import { PvzfSpriteComponent } from '../../../shared/pvzf-sprite/pvzf-sprite';
import { spriteAvif, spriteWebp } from '../../../../services/utils/sprite-derivatives';
import { ContentBlockType } from '../../../../models/tutorial/tutorial.model';
import {
  CALLOUT_FAMILIES,
  CalloutFamily,
  CalloutVariant,
  calloutsByFamily,
} from '../../../../models/tutorial/callout-catalog';

/** Familles de la palette de création visuelle (#12). Regroupe les blocs de base
 *  ET les variantes de callout sous une taxonomie unique. */
export type PaletteFamily = 'Structure' | 'Pedagogy' | 'Alert' | 'Media' | 'Lore';

/**
 * Item de palette : soit un type de bloc simple (`block`), soit une variante de
 * callout pré-remplie (`callout`). Insérable au clic ou par drag-to-canvas.
 */
export interface PaletteItem {
  /** Identité stable pour le tracking @for et le payload de drag. */
  id: string;
  kind: 'block' | 'callout';
  /** Type de bloc à créer (les callouts produisent un bloc 'callout'). */
  blockType: ContentBlockType;
  /** Variante de callout (kind === 'callout'). */
  variant?: CalloutVariant;
  /** Asset d'icône (sprite PvZ). */
  icon: string;
  /** Dérivés optimisés de l'icône (null si la source n'est pas un PNG). */
  iconAvif: string | null;
  iconWebp: string | null;
  /** Clé i18n du libellé court. */
  nameKey: string;
}

export interface PaletteGroup {
  family: PaletteFamily;
  labelKey: string;
  items: PaletteItem[];
}

/** Ordre d'affichage des familles dans la palette. */
export const PALETTE_FAMILY_ORDER: readonly PaletteFamily[] = ['Structure', 'Pedagogy', 'Alert', 'Media', 'Lore'];

/** Icônes des blocs de base (réutilisent les sprites de charte). */
const BLOCK_ICONS: Readonly<Record<string, string>> = {
  markdown: 'assets/pvzf/book.png',
  code: 'assets/pvzf/panneau.png',
  video: 'assets/pvzf/bubble.png',
  image: 'assets/pvzf/parchemin.png',
  gallery: 'assets/pvzf/parchemin.png',
  compare: 'assets/pvzf/arrow.png',
};

/** Famille de palette d'accueil de chaque type de bloc de base. */
const BLOCK_FAMILY: Readonly<Record<string, PaletteFamily>> = {
  markdown: 'Structure',
  code: 'Structure',
  video: 'Media',
  image: 'Media',
  gallery: 'Media',
  compare: 'Media',
};

/** Mappe une famille de callout (catalogue) vers une famille de palette. */
function calloutFamilyToPalette(family: CalloutFamily): PaletteFamily {
  return family === 'Pedagogy' ? 'Pedagogy' : family === 'Alert' ? 'Alert' : family === 'Lore' ? 'Lore' : 'Structure';
}

/** Construit les groupes de la palette à partir des blocs de base + du catalogue de callouts. */
export function buildPaletteGroups(): PaletteGroup[] {
  const baseBlocks: ContentBlockType[] = ['markdown', 'code', 'video', 'image', 'gallery', 'compare'];
  const groups = new Map<PaletteFamily, PaletteItem[]>(
    PALETTE_FAMILY_ORDER.map((f) => [f, [] as PaletteItem[]]),
  );

  for (const type of baseBlocks) {
    groups.get(BLOCK_FAMILY[type])!.push({
      id: `block:${type}`,
      kind: 'block',
      blockType: type,
      icon: BLOCK_ICONS[type],
      iconAvif: spriteAvif(BLOCK_ICONS[type]),
      iconWebp: spriteWebp(BLOCK_ICONS[type]),
      nameKey: `tutorial.lessonEditor.blockType.${type}`,
    });
  }

  for (const family of CALLOUT_FAMILIES) {
    for (const variant of calloutsByFamily(family)) {
      groups.get(calloutFamilyToPalette(family))!.push({
        id: `callout:${variant.id}`,
        kind: 'callout',
        blockType: 'callout',
        variant,
        icon: variant.icon,
        iconAvif: spriteAvif(variant.icon),
        iconWebp: spriteWebp(variant.icon),
        nameKey: variant.nameKey,
      });
    }
  }

  return PALETTE_FAMILY_ORDER.map((family) => ({
    family,
    labelKey: `tutorial.lessonEditor.family.${family}`,
    items: groups.get(family)!,
  })).filter((g) => g.items.length > 0);
}

@Component({
  selector: 'app-block-palette',
  standalone: true,
  imports: [DragDropModule, TranslateModule, PvzfSpriteComponent],
  templateUrl: './block-palette.html',
  styleUrl: './block-palette.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlockPaletteComponent {
  /** Drop lists du canvas parent vers lesquelles les items sont draggables. */
  readonly connectedTo = input<CdkDropList[]>([]);

  /** Item inséré au clic (le drop direct passe par les drop lists du parent). */
  readonly insert = output<PaletteItem>();

  /** Drawer de palette ouvert (écrans étroits ; aside fixe sur desktop). */
  readonly drawerOpen = signal<boolean>(false);

  /** Familles dépliées dans l'accordéon de la palette (multi-ouverture). */
  protected readonly openFamilies = signal<ReadonlySet<PaletteFamily>>(
    new Set<PaletteFamily>(PALETTE_FAMILY_ORDER),
  );

  protected readonly paletteGroups: readonly PaletteGroup[] = buildPaletteGroups();

  protected isFamilyOpen(family: PaletteFamily): boolean {
    return this.openFamilies().has(family);
  }

  protected toggleFamily(family: PaletteFamily): void {
    this.openFamilies.update((set) => {
      const next = new Set(set);
      if (next.has(family)) next.delete(family);
      else next.add(family);
      return next;
    });
  }

  toggleDrawer(): void {
    this.drawerOpen.update((v) => !v);
  }

  closeDrawer(): void {
    this.drawerOpen.set(false);
  }

  /** Echap referme le drawer palette (a11y mobile : pas de focus piégé hors écran). */
  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    if (this.drawerOpen()) {
      this.drawerOpen.set(false);
    }
  }

  /** Insertion au clic ; sur écran étroit, referme le drawer. */
  protected onItemActivate(item: PaletteItem): void {
    this.drawerOpen.set(false);
    this.insert.emit(item);
  }
}
