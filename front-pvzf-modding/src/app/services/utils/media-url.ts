import { environment } from '../../../environments/environment';

import { MediaImage } from '../../models/tutorial/tutorial.model';

/**
 * Résolution centralisée d'une URL de média consommable dans un `<img src>`.
 *
 * Les médias uploadés (leçons, forum) sont persistés en chemin RELATIF
 * (`uploads/…/x.webp`) — portable entre environnements. À l'affichage, ce chemin
 * doit être préfixé par l'origine qui sert les médias (`environment.apiUrl`),
 * faute de quoi le navigateur le résout relativement à la route courante du front
 * (origine ≠ back en dev, ou déploiement multi-origine) → 404 silencieux.
 *
 * Laisse intactes les URLs déjà absolues (`http(s)://`, protocol-relative, `data:`)
 * et tout chemin qui n'est pas sous `uploads/`.
 */
export function resolveMediaUrl(src: string | null | undefined): string {
  if (!src) return '';
  if (/^(https?:)?\/\//i.test(src) || src.startsWith('data:')) {
    return src;
  }
  const path = src.replace(/^\/+/, '');
  return path.startsWith('uploads/') ? `${environment.apiUrl}/${path}` : src;
}

/**
 * Résout chaque URL d'un attribut `srcset` (`url 480w, url 960w, …`) en préservant
 * les descripteurs de largeur/densité. Retourne `null` si vide.
 */
export function resolveMediaSrcset(srcset: string | null | undefined): string | null {
  if (!srcset) return null;
  const resolved = srcset
    .split(',')
    .map((entry) => entry.trim())
    .filter(Boolean)
    .map((entry) => {
      const [url, ...descriptors] = entry.split(/\s+/);
      return [resolveMediaUrl(url), ...descriptors].join(' ');
    })
    .join(', ');
  return resolved || null;
}

/**
 * Copie d'une `MediaImage` dont les URLs servables (url/srcset/avifSrcset) sont absolutisées.
 * Les champs srcset/avifSrcset absents le restent (pas de clé `undefined` ajoutée).
 */
export function resolveMediaImage(image: MediaImage): MediaImage {
  const resolved: MediaImage = { ...image, url: resolveMediaUrl(image.url) };
  const srcset = resolveMediaSrcset(image.srcset);
  const avifSrcset = resolveMediaSrcset(image.avifSrcset);
  if (srcset) {
    resolved.srcset = srcset;
  } else {
    delete resolved.srcset;
  }
  if (avifSrcset) {
    resolved.avifSrcset = avifSrcset;
  } else {
    delete resolved.avifSrcset;
  }
  return resolved;
}
