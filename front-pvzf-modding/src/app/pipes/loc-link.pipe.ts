import { Pipe, PipeTransform, inject } from '@angular/core';

import { LanguageService } from '../services/core/language';

/** Entrée acceptée : chemin absolu (`'/forum'`) ou tableau de commandes (`['/forum', slug]`). */
export type RouterCommands = string | readonly unknown[];

/** Renvoie true pour les cibles externes/ancres qu'il ne faut pas préfixer. */
const isExternal = (value: string): boolean =>
  /^(https?:|mailto:|tel:|#)/i.test(value) || value.startsWith('//');

/**
 * Préfixe une URL interne (chemin, query, fragment) par le segment de langue, pour
 * `Router.navigateByUrl` : contrairement aux commandes, la query et le fragment sont
 * analysés au lieu d'être encodés dans le dernier segment (`/forum/x#c3`).
 * Les cibles externes sont renvoyées telles quelles.
 */
export function localizeUrl(url: string, lang: string): string {
  if (isExternal(url)) return url;
  return `/${lang}${url.startsWith('/') ? url : `/${url}`}`;
}

/**
 * Préfixe une cible de navigation interne par le segment de langue.
 * Centralise la logique partagée par le pipe, les guards et les services.
 *
 * `'/forum'`            -> `['/', lang, 'forum']`
 * `'/'`                 -> `['/', lang]`
 * `['/forum', slug]`    -> `['/', lang, 'forum', slug]`
 * `'http://…'` / `'#x'` -> renvoyé tel quel (non préfixé).
 */
export function localizeCommands(commands: RouterCommands, lang: string): unknown[] | string {
  if (typeof commands === 'string') {
    if (isExternal(commands)) {
      return commands;
    }
    const segments = commands.split('/').filter((s) => s.length > 0);
    return ['/', lang, ...segments];
  }

  if (commands.length === 0) {
    return ['/', lang];
  }

  const [first, ...rest] = commands;
  if (typeof first === 'string') {
    if (isExternal(first)) {
      return [...commands];
    }
    const segments = first.split('/').filter((s) => s.length > 0);
    return ['/', lang, ...segments, ...rest];
  }

  // Cas marginal (commande non-string en tête) : on préfixe sans toucher au reste.
  return ['/', lang, ...commands];
}

/**
 * Transforme une cible `routerLink` interne en tableau de commandes préfixé par
 * la langue active (`/:lang/...`). Impure : se réévalue quand la langue change.
 */
@Pipe({
  name: 'locLink',
  standalone: true,
  pure: false,
})
export class LocLinkPipe implements PipeTransform {
  private readonly language = inject(LanguageService);

  transform(commands: RouterCommands): unknown[] | string {
    return localizeCommands(commands, this.language.current());
  }
}
