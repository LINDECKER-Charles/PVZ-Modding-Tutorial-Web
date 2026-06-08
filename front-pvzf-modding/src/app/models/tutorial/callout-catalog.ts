/**
 * Catalogue des callouts pédagogiques (le différenciateur produit).
 *
 * Source de vérité visuelle : `design/app/data.js`. Les 11 variantes partagent
 * une seule anatomie (pastille/mascotte, tone tag, heading, corps Markdown) et
 * ne se distinguent que par leur famille, leur média et leur jeu de couleurs.
 *
 * Couleurs : on ne stocke ici que des NOMS de variables CSS (définies dans
 * `tokens.css`, namespace `--co-*`) afin de rester theme-aware et 100 % charte.
 * Les libellés (heading par défaut, tone, corps d'exemple) sont des clés i18n :
 * aucun texte en dur.
 *
 * L'allowlist back (ordre inclus) est `CALLOUT_VARIANT_IDS`.
 */

export type CalloutFamily = 'Structure' | 'Pedagogy' | 'Alert' | 'Lore';
export type CalloutKind = 'icon' | 'mascot';

export interface CalloutVariant {
  /** Identifiant contractuel (== back allowlist). */
  id: string;
  family: CalloutFamily;
  /** Libellé court technique (clé i18n résolue côté composant). */
  nameKey: string;
  /** Chemin de l'asset (icône ou sprite mascotte). */
  icon: string;
  kind: CalloutKind;
  /** Variables CSS (charte) pilotant accent / fond / liseré. */
  accentVar: string;
  bgVar: string;
  borderVar: string;
  /** Clés i18n du heading par défaut, du tone tag et du corps d'exemple. */
  headingKey: string;
  toneKey: string;
  sampleKey: string;
  /** Variantes « célébration » au fond saturé : ink clair + relief. */
  light?: boolean;
  /** Sprite mascotte distinct de l'icône (ex. recap : badge + mascotte). */
  mascotImage?: string;
}

const A = 'assets/pvzf/';

/** Préfixe commun des clés i18n. */
const K = 'tutorial.callout.variant.';

function v(id: string): { nameKey: string; headingKey: string; toneKey: string; sampleKey: string } {
  return {
    nameKey: `${K}${id}.name`,
    headingKey: `${K}${id}.heading`,
    toneKey: `${K}${id}.tone`,
    sampleKey: `${K}${id}.sample`,
  };
}

/**
 * Les 11 variantes. L'ordre fait foi (palette + page vitrine) et correspond
 * à l'allowlist back.
 */
export const CALLOUT_VARIANTS: readonly CalloutVariant[] = [
  // ---- Structure : cadrer la leçon ----
  {
    id: 'objectives', family: 'Structure', icon: A + 'panneau.png', kind: 'icon',
    accentVar: '--co-objectives-accent', bgVar: '--co-objectives-bg', borderVar: '--co-objectives-border',
    ...v('objectives'),
  },
  {
    id: 'prereq', family: 'Structure', icon: A + 'silver-lock.png', kind: 'icon',
    accentVar: '--co-prereq-accent', bgVar: '--co-prereq-bg', borderVar: '--co-prereq-border',
    ...v('prereq'),
  },
  {
    id: 'steps', family: 'Structure', icon: A + 'arrow.png', kind: 'icon',
    accentVar: '--co-steps-accent', bgVar: '--co-steps-bg', borderVar: '--co-steps-border',
    ...v('steps'),
  },
  // ---- Pedagogy : enseigner & illustrer ----
  {
    id: 'tip', family: 'Pedagogy', icon: A + 'mascotte-protips.png', kind: 'mascot',
    accentVar: '--co-tip-accent', bgVar: '--co-tip-bg', borderVar: '--co-tip-border',
    ...v('tip'),
  },
  {
    id: 'idea', family: 'Pedagogy', icon: A + 'mascotte-thinking.png', kind: 'mascot',
    accentVar: '--co-idea-accent', bgVar: '--co-idea-bg', borderVar: '--co-idea-border',
    ...v('idea'),
  },
  {
    id: 'note', family: 'Pedagogy', icon: A + 'book.png', kind: 'icon',
    accentVar: '--co-note-accent', bgVar: '--co-note-bg', borderVar: '--co-note-border',
    ...v('note'),
  },
  {
    id: 'example', family: 'Pedagogy', icon: A + 'bubble.png', kind: 'icon',
    accentVar: '--co-example-accent', bgVar: '--co-example-bg', borderVar: '--co-example-border',
    ...v('example'),
  },
  // ---- Alert : avertir & protéger ----
  {
    id: 'warning', family: 'Alert', icon: A + 'mascotte-warning.png', kind: 'mascot',
    accentVar: '--co-warning-accent', bgVar: '--co-warning-bg', borderVar: '--co-warning-border',
    ...v('warning'),
  },
  {
    id: 'danger', family: 'Alert', icon: A + 'goodzombies.png', kind: 'mascot',
    accentVar: '--co-danger-accent', bgVar: '--co-danger-bg', borderVar: '--co-danger-border',
    ...v('danger'),
  },
  // ---- Lore : flavor & récompense ----
  {
    id: 'lore', family: 'Lore', icon: A + 'parchemin.png', kind: 'icon',
    accentVar: '--co-lore-accent', bgVar: '--co-lore-bg', borderVar: '--co-lore-border',
    ...v('lore'),
  },
  {
    id: 'recap', family: 'Lore', icon: A + 'gold-badge.png', kind: 'mascot', mascotImage: A + 'mascotte-protips.png',
    accentVar: '--co-recap-accent', bgVar: '--co-recap-bg', borderVar: '--co-recap-border', light: true,
    ...v('recap'),
  },
];

/** Allowlist contractuelle (ids), dérivée de l'ordre du catalogue. */
export const CALLOUT_VARIANT_IDS: readonly string[] = CALLOUT_VARIANTS.map((c) => c.id);

/** Ordre d'affichage des familles dans la palette / la vitrine. */
export const CALLOUT_FAMILIES: readonly CalloutFamily[] = ['Structure', 'Pedagogy', 'Alert', 'Lore'];

const VARIANTS_BY_ID = new Map<string, CalloutVariant>(CALLOUT_VARIANTS.map((c) => [c.id, c]));

/** Résout une variante par id (undefined si hors allowlist). */
export function getCalloutVariant(id: string | null | undefined): CalloutVariant | undefined {
  return id ? VARIANTS_BY_ID.get(id) : undefined;
}

/** Groupe les variantes par famille (ordre du catalogue préservé). */
export function calloutsByFamily(family: CalloutFamily): CalloutVariant[] {
  return CALLOUT_VARIANTS.filter((c) => c.family === family);
}

/** Clé i18n du libellé de famille. */
export function calloutFamilyKey(family: CalloutFamily): string {
  return `tutorial.callout.family.${family}`;
}
