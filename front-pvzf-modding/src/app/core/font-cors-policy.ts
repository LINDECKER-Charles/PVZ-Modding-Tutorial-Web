/**
 * Polices servies en CORS ouvert. Les e-mails transactionnels (back, `EmailLayout`) les
 * déclarent en `@font-face` depuis un document d'une autre origine (client de messagerie) :
 * sans `Access-Control-Allow-Origin`, le moteur refuse la police et retombe sur le repli
 * système. Les fichiers sont publics, l'en-tête n'expose rien.
 */
const PUBLIC_FONT = /[\\/]assets[\\/]fonts[\\/][^\\/]+\.woff2$/;

export const FONT_CORS_ORIGIN = '*';

/** Vrai pour une police de `browser/assets/fonts/`, d'après son chemin disque. */
export function isPublicFont(filePath: string): boolean {
  return PUBLIC_FONT.test(filePath);
}
