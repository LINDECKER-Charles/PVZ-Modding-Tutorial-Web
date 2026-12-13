import { Pipe, PipeTransform } from '@angular/core';

import { TranslateOrPipe } from './translate-or.pipe';

/** Clé i18n du nom d'une catégorie du forum : catalogue `categories.<slug>`. */
export const categoryLabelKey = (slug: string): string => `categories.${slug}`;

/**
 * Nom affiché d'une catégorie du forum : traduction `categories.<slug>` de la langue
 * courante, sinon le nom stocké en base (catégorie absente des catalogues).
 *
 * Usage : `{{ topic.categoryName | categoryLabel: topic.categorySlug }}`.
 */
@Pipe({ name: 'categoryLabel', pure: false })
export class CategoryLabelPipe extends TranslateOrPipe implements PipeTransform {
  override transform(name: string | null | undefined, slug?: string | null): string {
    return slug ? super.transform(categoryLabelKey(slug), name ?? slug) : (name ?? '');
  }
}
