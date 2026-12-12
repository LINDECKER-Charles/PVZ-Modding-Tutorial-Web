/**
 * Coupe le surlignage automatique de Prism (`highlightAll` au chargement du module) : le code
 * est déjà coloré au rendu, serveur comme client, et ce second passage reconstruisait chaque
 * bloc après l'hydratation. Prism lit `Prism.manual` à son évaluation : ce module doit être
 * importé avant `prismjs`.
 */
const scope = globalThis as { Prism?: { manual?: boolean } };
scope.Prism = { ...scope.Prism, manual: true };
