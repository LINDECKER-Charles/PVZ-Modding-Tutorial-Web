// Build conteneur : une seule image promue staging -> prod (build-once). L'origine
// publique n'est pas figée au build, elle est résolue au chargement du module :
//  - serveur SSR : `PVZF_SITE_URL` (exigée au démarrage, cf. server.ts) ;
//  - navigateur  : origine du document, servi par définition depuis l'origine publique.
// Pages et API partagent cette origine (routage par chemin dans le stack). Pendant le
// SSR, les appels API sont redirigés vers l'API interne (cf. ssr-api-origin.interceptor.ts).
const publicOrigin = (
  typeof process === 'undefined'
    ? globalThis.location?.origin
    : process.env['PVZF_SITE_URL']
) ?? '';

export const environment = {
  appName: "PVZF-Modding",
  production: true,
  apiUrl: publicOrigin.replace(/\/+$/, ''),
  siteUrl: publicOrigin.replace(/\/+$/, ''),
  // Image promue telle quelle staging -> prod : hors index tant que l'environnement
  // ne pose pas explicitement PVZF_SEO_INDEXABLE=true (cf. site.config.ts).
  seoIndexable: false
};
