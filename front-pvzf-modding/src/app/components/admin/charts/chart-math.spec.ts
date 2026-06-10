import {
  areaPath,
  donutSegments,
  maxIndex,
  maxValue,
  niceMax,
  percentOf,
  polylinePoints,
  safeValue,
  scaleLinear,
  seriesToPoints,
  sumValues,
  truncateLabel,
} from './chart-math';

describe('chart-math', () => {
  describe('safeValue', () => {
    it('garde les valeurs positives finies', () => {
      expect(safeValue(12)).toBe(12);
    });
    it('ramène NaN/Infinity/négatif à 0', () => {
      expect(safeValue(NaN)).toBe(0);
      expect(safeValue(Infinity)).toBe(0);
      expect(safeValue(-5)).toBe(0);
    });
  });

  describe('niceMax', () => {
    it('arrondit à une borne 1/2/5 × 10^n', () => {
      expect(niceMax(7)).toBe(10);
      expect(niceMax(12)).toBe(20);
      expect(niceMax(48)).toBe(50);
      expect(niceMax(120)).toBe(200);
    });
    it('max<=0 → 1 (jamais 0, évite la division par zéro)', () => {
      expect(niceMax(0)).toBe(1);
      expect(niceMax(-3)).toBe(1);
      expect(niceMax(NaN)).toBe(1);
    });
  });

  describe('scaleLinear', () => {
    it('mappe le domaine sur la plage', () => {
      expect(scaleLinear(5, 0, 10, 0, 100)).toBe(50);
    });
    it('domaine dégénéré → milieu de plage', () => {
      expect(scaleLinear(5, 4, 4, 0, 100)).toBe(50);
    });
  });

  describe('seriesToPoints', () => {
    it('tableau vide → aucun point', () => {
      expect(seriesToPoints([], 100, 50, 5, 10)).toEqual([]);
    });
    it('valeur unique → point centré, pas de NaN', () => {
      const pts = seriesToPoints([7], 100, 50, 5, 10);
      expect(pts.length).toBe(1);
      expect(pts[0].x).toBe(50);
      expect(Number.isNaN(pts[0].y)).toBe(false);
    });
    it('max=0 → toutes les ordonnées au sol, sans NaN', () => {
      const pts = seriesToPoints([0, 0, 0], 100, 50, 5, 0);
      pts.forEach((p) => expect(Number.isNaN(p.y)).toBe(false));
    });
    it('plusieurs valeurs → x équiréparti', () => {
      const pts = seriesToPoints([1, 2, 3], 100, 50, 0, 3);
      expect(pts[0].x).toBe(0);
      expect(pts[2].x).toBe(100);
    });
  });

  describe('polylinePoints / areaPath', () => {
    it('sérialise les points', () => {
      expect(polylinePoints([{ x: 1, y: 2 }, { x: 3, y: 4 }])).toBe('1,2 3,4');
    });
    it('areaPath vide si aucun point', () => {
      expect(areaPath([], 50)).toBe('');
    });
    it('areaPath ferme le tracé au sol', () => {
      const d = areaPath([{ x: 0, y: 10 }, { x: 10, y: 5 }], 20);
      expect(d.startsWith('M0 20')).toBe(true);
      expect(d.endsWith('Z')).toBe(true);
    });
  });

  describe('donutSegments', () => {
    it('répartit la circonférence selon les fractions', () => {
      const segs = donutSegments([1, 1, 2], 100);
      expect(segs.map((s) => Math.round(s.dash))).toEqual([25, 25, 50]);
      expect(segs[0].offset).toBe(0);
    });
    it('total nul → fractions 0, aucun NaN', () => {
      const segs = donutSegments([0, 0], 100);
      segs.forEach((s) => {
        expect(s.fraction).toBe(0);
        expect(Number.isNaN(s.dash)).toBe(false);
      });
    });
    it('tableau vide → aucun segment', () => {
      expect(donutSegments([], 100)).toEqual([]);
    });
  });

  describe('agrégats', () => {
    it('percentOf gère le total nul', () => {
      expect(percentOf(3, 12)).toBe(25);
      expect(percentOf(3, 0)).toBe(0);
    });
    it('sumValues / maxValue sanitisent', () => {
      expect(sumValues([1, NaN, 2, -3])).toBe(3);
      expect(maxValue([1, 9, NaN, 4])).toBe(9);
      expect(maxValue([])).toBe(0);
    });
    it('maxIndex renvoie -1 sur tableau vide', () => {
      expect(maxIndex([])).toBe(-1);
      expect(maxIndex([1, 5, 2])).toBe(1);
    });
  });

  describe('truncateLabel', () => {
    it('laisse intacts les libellés courts', () => {
      expect(truncateLabel('court', 28)).toBe('court');
    });
    it('tronque avec ellipse', () => {
      const out = truncateLabel('abcdefghij', 5);
      expect(out.endsWith('…')).toBe(true);
      expect(out.length).toBeLessThanOrEqual(5);
    });
  });
});
