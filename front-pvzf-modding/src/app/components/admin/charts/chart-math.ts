/**
 * Helpers géométriques purs pour les charts SVG.
 *
 * Tout est calculé en TypeScript pur à partir des données (aucune mesure DOM,
 * compatible SSR). Robustesse : tableau vide, valeur unique, valeurs nulles ou
 * max=0 ne doivent jamais produire de NaN/Infinity dans le SVG.
 */

/** Sanitise une valeur numérique : NaN/Infinity/négatif → 0. */
export function safeValue(v: number): number {
  return Number.isFinite(v) && v > 0 ? v : 0;
}

/** Arrondit un maximum brut à une borne d'axe « jolie » (1/2/5 × 10^n). */
export function niceMax(rawMax: number): number {
  const max = safeValue(rawMax);
  if (max <= 0) {
    return 1;
  }
  const exponent = Math.floor(Math.log10(max));
  const magnitude = Math.pow(10, exponent);
  const fraction = max / magnitude;
  let niceFraction: number;
  if (fraction <= 1) {
    niceFraction = 1;
  } else if (fraction <= 2) {
    niceFraction = 2;
  } else if (fraction <= 5) {
    niceFraction = 5;
  } else {
    niceFraction = 10;
  }
  return niceFraction * magnitude;
}

/**
 * Échelle linéaire domaine → plage. Domaine dégénéré (d0 === d1) → milieu de la
 * plage (évite la division par zéro). Ne clampe pas hors domaine.
 */
export function scaleLinear(
  value: number,
  d0: number,
  d1: number,
  r0: number,
  r1: number,
): number {
  if (d1 === d0) {
    return (r0 + r1) / 2;
  }
  return r0 + ((value - d0) / (d1 - d0)) * (r1 - r0);
}

export interface Point2D {
  x: number;
  y: number;
}

/**
 * Convertit une série de valeurs en points (x équiréparti, y inversé pour SVG).
 * Une seule valeur → point centré horizontalement. `maxValue<=0` → ligne plate
 * au sol. Les valeurs sont sanitisées.
 */
export function seriesToPoints(
  values: number[],
  width: number,
  height: number,
  padding: number,
  maxValue: number,
): Point2D[] {
  const n = values.length;
  if (n === 0) {
    return [];
  }
  const max = niceMax(maxValue);
  const innerW = width - padding * 2;
  const innerH = height - padding * 2;
  const stepX = n > 1 ? innerW / (n - 1) : 0;
  return values.map((raw, i) => {
    const v = safeValue(raw);
    const x = n > 1 ? padding + stepX * i : width / 2;
    const y = padding + innerH - (v / max) * innerH;
    return { x, y };
  });
}

/** Sérialise des points en attribut `points` de `<polyline>` (« x,y x,y … »). */
export function polylinePoints(points: Point2D[]): string {
  return points.map((p) => `${round(p.x)},${round(p.y)}`).join(' ');
}

/**
 * Construit le tracé d'aire fermée sous une polyline (du 1er point, le long de
 * la courbe, descente au sol, retour). Vide si moins d'un point.
 */
export function areaPath(points: Point2D[], baselineY: number): string {
  if (points.length === 0) {
    return '';
  }
  const first = points[0];
  const last = points[points.length - 1];
  const line = points.map((p) => `L${round(p.x)} ${round(p.y)}`).join(' ');
  return `M${round(first.x)} ${round(baselineY)} ${line} L${round(last.x)} ${round(
    baselineY,
  )} Z`;
}

export interface DonutSegment {
  /** Valeur d'origine sanitisée. */
  value: number;
  /** Part [0..1] du total. */
  fraction: number;
  /** Longueur du dash (= circonférence × fraction). */
  dash: number;
  /** Décalage négatif cumulatif pour positionner le segment sur le cercle. */
  offset: number;
  /** Indice d'origine dans le tableau d'entrée. */
  index: number;
}

/**
 * Calcule les `stroke-dasharray`/`stroke-dashoffset` de chaque segment d'un
 * donut. Total nul → segments à fraction 0 (anneau vide, pas de NaN). Les
 * segments démarrent à 12h (le `<circle>` doit être tourné de -90° via CSS/SVG).
 */
export function donutSegments(
  values: number[],
  circumference: number,
): DonutSegment[] {
  const sanitized = values.map(safeValue);
  const total = sanitized.reduce((a, b) => a + b, 0);
  let cumulative = 0;
  return sanitized.map((value, index) => {
    const fraction = total > 0 ? value / total : 0;
    const dash = fraction * circumference;
    const offset = -cumulative * circumference;
    cumulative += fraction;
    return { value, fraction, dash, offset, index };
  });
}

/** Pourcentage entier d'une valeur dans un total (total nul → 0). */
export function percentOf(value: number, total: number): number {
  const v = safeValue(value);
  const t = safeValue(total);
  return t > 0 ? Math.round((v / t) * 100) : 0;
}

/** Somme sanitisée d'un tableau de valeurs. */
export function sumValues(values: number[]): number {
  return values.reduce((acc, v) => acc + safeValue(v), 0);
}

/** Maximum sanitisé (0 si vide). */
export function maxValue(values: number[]): number {
  return values.reduce((acc, v) => Math.max(acc, safeValue(v)), 0);
}

/** Indice de la valeur max (premier atteint) ; -1 si vide. */
export function maxIndex(values: number[]): number {
  let idx = -1;
  let best = -Infinity;
  values.forEach((raw, i) => {
    const v = safeValue(raw);
    if (v > best) {
      best = v;
      idx = i;
    }
  });
  return idx;
}

/** Arrondi à 2 décimales pour limiter la taille du SVG sérialisé. */
export function round(n: number): number {
  return Math.round(n * 100) / 100;
}

/** Tronque un libellé au-delà de `max` caractères avec une ellipse. */
export function truncateLabel(label: string, max = 28): string {
  if (label.length <= max) {
    return label;
  }
  return `${label.slice(0, Math.max(0, max - 1)).trimEnd()}…`;
}
