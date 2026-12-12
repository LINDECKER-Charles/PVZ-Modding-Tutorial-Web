import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Params, RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

/**
 * Pagination numérotée « 1 … 4 5 6 … N » avec ellipses, flèches ‹ › et
 * ligne « Affichage X–Y sur N ». Remplace les paginations prev/next plates.
 *
 * Navigable au clavier (boutons natifs). Émet `pageChange` (1-based) ; le
 * conteneur reste maître de l'état (composant contrôlé).
 *
 * Mode lien (`pageParam`) : chaque page est un `<a href="?page=N">` crawlable
 * (pages publiques indexables) ; la navigation passe par le routeur et le
 * conteneur suit le paramètre d'URL — `pageChange` n'est alors pas émis.
 */
@Component({
  selector: 'app-pagination',
  standalone: true,
  imports: [TranslateModule, RouterLink],
  templateUrl: './pagination.html',
  styleUrl: './pagination.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaginationComponent {
  /** Page courante (1-based). */
  readonly page = input.required<number>();
  /** Taille de page (pour les bornes de la ligne de résumé). */
  readonly pageSize = input<number>(20);
  /** Nombre total d'éléments. */
  readonly total = input<number>(0);
  /** Pages voisines affichées de part et d'autre de la page courante. */
  readonly siblings = input<number>(1);

  /**
   * Nom du paramètre de requête portant la page (ex. `'page'`) : active le mode lien.
   * La page 1 n'a pas de paramètre (URL canonique de la liste).
   */
  readonly pageParam = input<string | null>(null);

  readonly pageChange = output<number>();

  readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.total() / Math.max(1, this.pageSize()))),
  );

  /** Page courante bornée à [1, totalPages] (robustesse aux valeurs hors plage). */
  readonly current = computed(() =>
    Math.min(this.totalPages(), Math.max(1, Math.floor(this.page()))),
  );

  readonly rangeFrom = computed(() =>
    this.total() === 0 ? 0 : (this.current() - 1) * this.pageSize() + 1,
  );
  readonly rangeTo = computed(() =>
    Math.min(this.total(), this.current() * this.pageSize()),
  );

  readonly canPrev = computed(() => this.current() > 1);
  readonly canNext = computed(() => this.current() < this.totalPages());

  /** Jetons de pagination : numéro de page, ou `null` pour une ellipse. */
  readonly tokens = computed<(number | null)[]>(() => {
    const total = this.totalPages();
    const current = this.current();
    const sib = Math.max(0, this.siblings());

    const pages = new Set<number>([1, total]);
    for (let p = current - sib; p <= current + sib; p++) {
      if (p >= 1 && p <= total) pages.add(p);
    }

    const sorted = [...pages].sort((a, b) => a - b);
    const out: (number | null)[] = [];
    let prev = 0;
    for (const p of sorted) {
      if (p - prev > 1) out.push(null);
      out.push(p);
      prev = p;
    }
    return out;
  });

  /** Paramètres de requête du lien vers `page` (mode lien), fusionnés avec l'URL courante. */
  protected pageQuery(param: string, page: number): Params {
    return { [param]: page > 1 ? page : null };
  }

  protected go(target: number): void {
    const clamped = Math.min(this.totalPages(), Math.max(1, target));
    if (clamped !== this.current()) this.pageChange.emit(clamped);
  }

  protected prev(): void {
    this.go(this.current() - 1);
  }

  protected next(): void {
    this.go(this.current() + 1);
  }
}
