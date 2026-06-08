/**
 * Presets de montants proposés sur la page de don, par type de don.
 *
 * Externalisés du composant pour faciliter l'ajustement produit sans toucher
 * à la logique de présentation. `highlight` marque le montant suggéré par défaut.
 */
export interface DonationPreset {
  amount: number;
  highlight?: boolean;
}

export const ONESHOT_PRESETS: readonly DonationPreset[] = [
  { amount: 3 },
  { amount: 5, highlight: true },
  { amount: 10 },
  { amount: 20 },
  { amount: 50 },
];

export const MONTHLY_PRESETS: readonly DonationPreset[] = [
  { amount: 2 },
  { amount: 5, highlight: true },
  { amount: 10 },
  { amount: 20 },
];

export const YEARLY_PRESETS: readonly DonationPreset[] = [
  { amount: 20 },
  { amount: 50, highlight: true },
  { amount: 100 },
  { amount: 200 },
];
