/**
 * Types présentationnels des graphiques admin.
 *
 * Volontairement découplés des DTOs de l'API (`api/admin/stats/*`) : le parent
 * mappe ses modèles serveur vers ces structures avant de les passer aux charts.
 * Les charts ne connaissent ni les noms de champs de l'API, ni l'i18n : tous les
 * libellés visibles (titres, légendes) sont fournis en inputs par le parent.
 */

/** Couleur logique d'une série/segment, résolue en token CSS thémable (clair/sombre). */
export type ChartTone =
  | 'accent'
  | 'success'
  | 'warning'
  | 'danger'
  | 'info'
  | 'neutral';

/** Point d'une série simple (courbe, sparkline mappée). */
export interface SeriesPoint {
  /** Libellé de l'abscisse (date formatée, catégorie…), déjà localisé par le parent. */
  label: string;
  /** Valeur numérique. NaN/Infinity sont traités comme 0 par les charts. */
  value: number;
}

/** Catégorie portant plusieurs valeurs (barres groupées multi-séries). */
export interface MultiSeriesPoint {
  /** Libellé de la catégorie (axe X). */
  label: string;
  /** Valeurs indexées par clé de série (ex. `topics`, `comments`). */
  values: MultiSeriesValue[];
}

export interface MultiSeriesValue {
  /** Identifiant de série, doit correspondre à une `ChartSeriesDef.key`. */
  key: string;
  value: number;
}

/** Définition d'une série pour les charts multi-séries (couleur + libellé légende). */
export interface ChartSeriesDef {
  key: string;
  /** Libellé de légende, déjà localisé par le parent. */
  label: string;
  tone: ChartTone;
}

/** Part d'un donut (répartition rôles, statuts, types de fichiers…). */
export interface DonutSlice {
  label: string;
  value: number;
  tone: ChartTone;
}

/** Élément d'un graphe en barres horizontales (langues, top endpoints…). */
export interface BarItem {
  label: string;
  value: number;
  /** Métadonnée optionnelle affichée en préfixe (ex. méthode HTTP « GET »). */
  meta?: string;
}
