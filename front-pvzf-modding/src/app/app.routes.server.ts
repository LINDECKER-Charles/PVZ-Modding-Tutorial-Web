import { RenderMode, ServerRoute } from '@angular/ssr';

/**
 * Stratégie de rendu par route (feature 09 — SEO).
 *
 * - `Client` : pages privées/authentifiées (admin, messagerie, éditeurs, profil...).
 *   Aucune valeur SEO (noindex), données dépendantes de la session navigateur.
 * - `Server` (fallback `**`) : toutes les pages publiques/indexables, y compris le
 *   contenu réel (modules, mini-cours, sujets forum). Indispensable : sans rendu
 *   serveur les crawlers ne voient ni contenu, ni titres/meta/JSON-LD par langue.
 *
 * Le prerender n'est pas utilisé : toutes les pages publiques sont préfixées par
 * `/:lang` (8 langues) et le contenu est dynamique ; le SSR à la demande couvre tout.
 */
const clientOnlyPaths: string[] = [
  // Flux d'authentification post-formulaire (tokens en query, session locale).
  ':lang/check-email',
  ':lang/verify',
  ':lang/send-reset-password',
  ':lang/reset',
  // Espace profil (privé) + profil public (noindex).
  ':lang/profil',
  ':lang/profil/password-change',
  ':lang/profil/email-change',
  ':lang/profil/name-change',
  ':lang/profil/slug-change',
  ':lang/profil/visibility',
  ':lang/profil/delete-account',
  ':lang/profil/:slug',
  // Social / messagerie / notifications (authentifié).
  ':lang/friend',
  ':lang/notifications',
  ':lang/messages',
  ':lang/messages/:conversationId',
  // Éditeurs et imports (MODDER+ / auteur).
  ':lang/forum/new',
  ':lang/forum/:slug/edit',
  ':lang/tutorial/import',
  ':lang/tutorial/module/new',
  ':lang/tutorial/module/:slug/edit',
  ':lang/tutorial/module/:moduleId/lecon/new',
  ':lang/tutorial/lecon/:slug/edit',
  // Retours Stripe + historique des dons (session).
  ':lang/donation/success',
  ':lang/donation/cancel',
  ':lang/donation/history',
  // Back-office (MODÉRATEUR+).
  ':lang/admin',
  ':lang/admin/**',
];

export const serverRoutes: ServerRoute[] = [
  ...clientOnlyPaths.map((path): ServerRoute => ({ path, renderMode: RenderMode.Client })),
  {
    path: '**',
    renderMode: RenderMode.Server,
  },
];
