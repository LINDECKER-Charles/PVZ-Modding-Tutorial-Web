// Karma config — n'override que ce dont on a besoin : reporters de coverage.
// Le builder @angular/build:karma fournit le reste (frameworks, instrumentation,
// browsers) ; on se contente d'ajouter une sortie cobertura + un résumé texte
// pour la consolidation effectuée par test.cmd à la racine du repo.
const path = require('path');

module.exports = function (config) {
  config.set({
    coverageReporter: {
      dir: path.join(__dirname, 'coverage'),
      subdir: '.',
      reporters: [
        { type: 'cobertura', file: 'cobertura-coverage.xml' },
        { type: 'text-summary' },
        { type: 'html', subdir: 'html' },
      ],
    },
  });
};
