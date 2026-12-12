// Build prod mesurable en local : optimisations production, mais API sur le
// back Development (:5050) et site servi par le serveur SSR dist (:4000).
export const environment = {
  appName: "PVZF-Modding",
  production: true,
  apiUrl: "http://localhost:5050",
  siteUrl: "http://localhost:4000",
  seoIndexable: true
};
