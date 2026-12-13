import { OnDestroy, Pipe, PipeTransform } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

/**
 * `translate` avec repli littéral : ngx-translate affiche la clé elle-même quand elle
 * manque au catalogue (ex. catégorie créée en base après coup) ; ce pipe affiche alors
 * `fallback`. Délègue au `TranslatePipe` (impur) pour suivre les changements de langue
 * et le chargement asynchrone des catalogues.
 *
 * Usage : `{{ option.labelKey | translateOr: option.label }}`.
 */
@Pipe({ name: 'translateOr', pure: false })
export class TranslateOrPipe implements PipeTransform, OnDestroy {
  private readonly translatePipe = new TranslatePipe();

  transform(key: string | null | undefined, fallback?: string | null): string {
    if (!key) return fallback ?? '';
    const translated: unknown = this.translatePipe.transform(key);
    return typeof translated === 'string' && translated !== key ? translated : (fallback ?? key);
  }

  ngOnDestroy(): void {
    this.translatePipe.ngOnDestroy();
  }
}
