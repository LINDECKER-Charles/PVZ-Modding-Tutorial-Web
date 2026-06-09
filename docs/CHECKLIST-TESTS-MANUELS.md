# Checklist de tests manuels — PVZ Modding Tutorial Web

Checklist de recette manuelle couvrant **toutes les features** (01→34), le **backlog de fixes** et les **vérifications transverses**. À dérouler avant une mise en prod ou après un gros lot de changements.

Réf. : [plan global](./PLAN-IMPLEMENTATION-GLOBAL.md) · [diagramme](./diagramme-dependances.md) · [fixes](./feature/FIX-backlog.md)

## Comment l'utiliser

Cocher chaque case **uniquement** si le comportement est correct **ET** propre (charté, sans émoji, traduit, accessible). En cas d'échec, noter le ticket en regard.

### Comptes de test nécessaires

- [ ] `USER` standard (× 2 minimum, pour tester messagerie/signalement entre comptes)
- [ ] `MODDEUR` (création de tutoriels)
- [ ] `MODÉRATEUR` (modération forum/MP)
- [ ] `ADMIN`
- [ ] `SUPER_ADMIN`
- [ ] 1 compte **gelé / BANNED**
- [ ] 1 compte **non vérifié** (email non confirmé)
- [ ] 1 visiteur **anonyme** (déconnecté)

### Environnements / navigateurs

- [ ] Desktop Chromium · [ ] Desktop Firefox · [ ] Mobile (≤ 400px) · [ ] Tablette (~768px)
- [ ] Thème **clair** · [ ] Thème **sombre**
- [ ] Au moins 2 langues : langue par défaut + une langue secondaire

---

## 0. Vérifications TRANSVERSES (à refaire sur CHAQUE page)

> Ces points s'appliquent partout. Les cocher page par page dans les sections suivantes, mais voici la grille de référence.

- [ ] **Zéro émoji** affiché (icônes = SVG `currentColor` ou sprites PvZ). Vérifier en priorité les posts forum (plus de 📂 catégorie, plus de 👁 vues).
- [ ] **i18n** : aucun texte en dur ; tout se traduit en changeant de langue ; pas de clé brute (`forum.xxx`) visible ; pluriels/dates localisés.
- [ ] **Thèmes clair/sombre** : lisibilité et contrastes OK dans les deux ; pas de couleur en dur cassée en sombre.
- [ ] **Responsive** : pas de débordement horizontal, pas d'élément tronqué/superposé ; cibles tactiles ≥ 44px.
- [ ] **États** : chargement (skeleton, pas de page blanche), vide (illustration + message utile), erreur (message + bouton réessayer).
- [ ] **Feedback** : toute action (succès/échec) produit un retour clair (toaster + inline si formulaire) — jamais de silence.
- [ ] **a11y clavier** : navigation au clavier, focus visible, ouverture/fermeture des modales au clavier (Échap), `alt`/`aria-label` présents.
- [ ] **Sécurité** : les actions interdites au rôle courant sont **absentes ET** rejetées côté serveur (tester en forçant l'appel si possible).

---

## 1. Authentification & rôles (socle)

- [ ] Inscription : email reçu, compte non vérifié tant que non confirmé.
- [ ] Connexion / déconnexion ; persistance de session (refresh).
- [ ] Un **compte non vérifié** est limité comme prévu.
- [ ] Changement de langue préférée pris en compte après reconnexion.
- [ ] **Rôles (feature 33)** : hiérarchie `SUPER_ADMIN > ADMIN > MODÉRATEUR > MODDEUR > USER`.
  - [ ] Un `MODDEUR` peut créer des tutos mais **pas** modérer.
  - [ ] Un `MODÉRATEUR` peut modérer mais **pas** créer de tuto (sauf décision PO inverse).
  - [ ] `CanActOn` : un MODÉRATEUR ne peut pas agir sur un MODÉRATEUR/ADMIN/SUPER_ADMIN.
  - [ ] Comptes existants `MODDER` migrés en `MODDEUR` (aucun rôle cassé).
  - [ ] Guards front : les menus/actions s'affichent selon le rôle.

## 2. Upload d'images & médias (01, 02, 18) + FIX-1

- [ ] Upload d'une image dans une **question** de forum (drag & drop + sélection).
- [ ] Upload d'une image dans un **bloc de tutoriel** (image / galerie / compare).
- [ ] **Texte alternatif obligatoire** demandé à l'upload (question/tuto) ; impossible de publier sans.
- [ ] Fichier non-image ou renommé (ex. `.exe` en `.png`) **rejeté** (validation magic-number).
- [ ] Fichier trop volumineux rejeté avec message clair.
- [ ] **L'image uploadée s'affiche** réellement après envoi (FIX-1 : `GET /uploads/forum-media/...` renvoie 200).
- [ ] **Formats alternatifs (02)** : l'image est servie en WebP/AVIF via `<picture>` (vérifier l'onglet réseau) + `loading="lazy"`.
- [ ] **Avatars (18)** : changer d'avatar génère des variantes ; affichage net en header/commentaires/profil ; fallback placeholder si absent.
- [ ] Suppression de la ressource → fichiers médias nettoyés.

## 3. Messagerie privée (03, 30, 16)

- [ ] Démarrer une conversation entre deux utilisateurs ; message **reçu en temps réel** (SignalR) sans rafraîchir.
- [ ] Historique persistant après refresh ; **« charger les messages plus anciens »** fonctionne.
- [ ] **Non-lus** : badge par conversation **et** compteur total ; remis à zéro à l'ouverture.
- [ ] **Accusés de lecture** (envoyé / lu) corrects.
- [ ] **Recherche** de conversations + bouton clear ; message « aucun résultat ».
- [ ] **Présence en ligne** / « vu il y a X » affichée.
- [ ] **`RoleTag`** affiché à côté du nom (modérateur/admin).
- [ ] **Photos en MP (16)** : joindre une photo, vignette + ouverture plein écran ; média **non accessible** à un non-membre de la conversation.
- [ ] **Compte gelé** : ne peut plus envoyer (composer désactivé/masqué).
- [ ] Séparateurs de jour, préfixe « Vous : », états vide/chargement/erreur illustrés.
- [ ] Un utilisateur **ne peut pas** ouvrir une conversation dont il n'est pas membre (test d'accès direct par URL/ID).

## 4. Notifications (04, 31)

- [ ] Une réponse à ma question / un vote / une demande d'ami génère une notification **en temps réel** (cloche + badge).
- [ ] Compteur de non-lues exact ; marquer lu (unitaire) et tout marquer lu.
- [ ] **Suppression unitaire** d'une notification (31).
- [ ] **Filtres par type** (All / Unread / Mentions / Replies / Reactions / Messages / Moderation) + empty par filtre.
- [ ] **Pastilles d'icônes** par type (SVG/sprite, pas d'émoji) + groupes temporels (Aujourd'hui/Hier/Avant).
- [ ] Messages **traduits** selon la langue (pas de texte figé, pas de HTML brut).
- [ ] Clic sur une notification → navigue vers la bonne cible (sujet, message…).
- [ ] Pagination numérotée + « Affichage X–Y sur N ».

## 5. Modération & signalement (05, 33, 34, 20)

- [ ] **Masquer / supprimer** un commentaire et un sujet (MODÉRATEUR+) ; l'auteur est **notifié** ; contenu masqué visible seulement par le staff (voile + motif).
- [ ] **Geler / dégeler** un compte : le gelé ne peut plus poster, voter, commenter, envoyer de MP ; dégel restaure le rôle précédent.
- [ ] Toutes les actions de modération apparaissent dans l'**audit log**.
- [ ] **Signalement (34)** : signaler un **poste**, un **commentaire**, un **message privé** (motif obligatoire, anti-doublon, anti-spam).
- [ ] Les signalements apparaissent dans la **page dédiée** MODÉRATEUR+ (filtres type/statut, aperçu, lien vers la cible).
- [ ] **Résoudre / rejeter** un signalement → résolution journalisée.
- [ ] **Fiche utilisateur admin (20 + FIX-3)** :
  - [ ] Onglets corrects : **« Questions »** (contributions) + **« Messages »** (MP) — plus de double « Messages ».
  - [ ] Onglet MP : liste de **conversations cliquables** (pas de messages en vrac) → détail d'une conversation.
  - [ ] Onglet **Images** : galerie des images uploadées par l'utilisateur (source + lien).
  - [ ] Consultation tracée dans l'audit ; un MODÉRATEUR ne peut pas inspecter un ADMIN/SUPER_ADMIN.

## 6. Tutoriels — Hub, module, leçon (06, 27, 28, 29, 15) + FIX-5

- [ ] **Hub (27)** : progression réelle (stepper Setup/Build/Ship), carte « reprendre » enrichie, badges leçons terminées, états vide/chargement/erreur illustrés.
- [ ] **Détail module (28 + FIX-5)** : le **titre de module est cliquable** depuis le hub → page détail accessible (plus orpheline) ; en-tête, progression du module, liste des mini-cours avec résumé, états verrouillé/fait, pont forum.
- [ ] **Multilingue (06 + FIX-5)** :
  - [ ] Créer un module en FR puis **ajouter facilement un brouillon de traduction** (EN) **sans saisir de slug** (sélecteur, pas de champ technique).
  - [ ] Les versions reliées sont **visibles** (badge de groupe / drapeaux) ; on voit qu'elles sont liées.
  - [ ] Le lecteur bascule FR↔EN sur la page tuto ; langue manquante → fallback explicite (pas de 404).
  - [ ] **Conflit / erreur** (déjà traduit, même langue) → message **inline** clair (plus de « rien ne se passe »).
- [ ] **Éditeur de leçon (29, 15)** : palette de blocs **sticky** (pas besoin de scroller) ; titre live + badge statut ; SunPicker difficulté ; drop-zone de fin ; aperçu live ; blocs image/gallery/compare préservés ; historique de versions OK.
- [ ] Gating MODDEUR : un non-MODDEUR ne peut pas accéder à l'édition (écran/redirection propre).

## 7. Export / Import de module (14)

- [ ] Exporter un module → fichier JSON/zip complet (leçons + blocs + médias) ; option « inclure les traductions ».
- [ ] Importer sur instance vierge → module + leçons + blocs **+ images** recréés dans le bon ordre.
- [ ] `schemaVersion` incompatible → **rejet** avec message clair.
- [ ] Conflit de slug géré (stratégie définie) ; double import **ne duplique pas**.
- [ ] Import **transactionnel** (échec partiel = aucun changement) + rapport d'import.
- [ ] Réservé MODDEUR+ / MODÉRATEUR selon décision.

## 8. Forum — liste & détail question (25, 26)

- [ ] **Liste (25)** : cartes chartées (badges pinned/locked/resolved/hot, extrait, tags, drapeau langue), compteur de **vues** sans émoji, upvote inline, pagination numérotée, double état vide.
- [ ] Filtres : tri (Recent/Top/Unanswered/Hot), masquer résolues, filtre **tag** actif, filtre **langue de contenu**, recherche + clear.
- [ ] Onglet « Mes brouillons » (scopé serveur) ; gating `canCreate` (gelé ne peut pas créer).
- [ ] **Détail question (26)** : rail de vote vertical, breadcrumb + méta (catégorie/vues/réponses), réactions « React to this post ».
  - [ ] **Vote ±1** (optimistic + rollback), **acceptation de réponse**, **snippets de code** (copier), **édition inline** de commentaire, **soft-delete**.
  - [ ] **Bookmark** et **Report** (signaler) fonctionnels.
  - [ ] Tri des commentaires (Top/Newest) ; bandeaux locked/hidden chartés ; micro-texte composer.

## 9. Admin — logs, stockage (17, 19) + FIX-1, FIX-4

- [ ] **Téléchargement des logs (17 + FIX-1)** : bouton admin → fichier/zip téléchargé **sans « network error »** ; filtre période ; réservé ADMIN+ ; téléchargement tracé.
- [ ] **Stockage (19)** : poids total `wwwroot`, répartition par dossier/extension, top fichiers, bouton recalculer.
- [ ] **Visualisation des images (FIX-4)** : depuis un dossier uploads, grille de **miniatures** + lien plein format + pagination ; anti-path-traversal (pas d'accès hors `wwwroot`).
- [ ] **Formulaire de contact (21)** : envoi depuis le footer (problème/feedback), demande persistée + visible dans l'admin + email reçu par les admins ; anti-spam ; même si l'email échoue, la demande est enregistrée.

## 10. Pré-prod (07, 08, 09, 10)

- [ ] **Mentions légales (07)** : pages légales/confidentialité/CGU accessibles depuis le footer, dans chaque langue ; bannière cookies si tracking.
- [ ] **Sharp assets statiques (08)** : assets raster servis en AVIF/WebP avec fallback.
- [ ] **SEO (09)** : titres/descriptions uniques par page ; OG/Twitter avec `og:image` ; `sitemap.xml` + `robots.txt` valides ; JSON-LD tutos/forum.
- [ ] **SEO multilingue (09 — critique)** — à tester dans ≥ 3 langues dont une non-latine (`zh-Hans`/`ja`) :
  - [ ] Désactiver le JS et charger `/{lang}/...` → **contenu + meta présents** (SSR effectif, pas une coquille vide).
  - [ ] `<title>` et `<meta description>` **traduits** dans la langue de l'URL (aucun texte FR résiduel sur `/zh-Hans/...`).
  - [ ] `<html lang>` correct selon l'URL.
  - [ ] Pages **contenu** (module, leçon, sujet) **indexables** (pas `noindex`) et présentes dans `sitemap.xml` par langue.
  - [ ] `hreflang` **réciproques + `x-default`** pointant les **vraies URLs** des traductions (`TranslationGroupId`) ; canonical propre par langue.
  - [ ] `og:locale` + `og:locale:alternate` ; JSON-LD avec `inLanguage`.
  - [ ] Inspection d'URL (Google Search Console / Rich Results) concluante par langue.
- [ ] **Check i18n (10)** : parcours complet dans une langue secondaire → aucun texte dans la langue par défaut ; aucune clé manquante.

## 11. Design / charte & purge émojis (32) + FIX-2

- [ ] **Aucun émoji** nulle part (re-balayer forum, tuto, messagerie, notifications, admin) — sprites/SVG uniquement.
- [ ] Décision PO sur le **☯ Fusion** appliquée (gardé tel quel ou converti en asset/SVG).
- [ ] Boutons/inputs/cards suivent une nomenclature unique chartée ; composants partagés (PageHead, EmptyState, ErrorState, Pagination, RoleTag) réutilisés partout.
- [ ] Cohérence visuelle clair **et** sombre.

## 12. Tests automatisés à exécuter aussi (11, 12, 13, 22, 23)

> Manuels, mais à lancer/vérifier dans le cadre de la recette.

- [ ] **Couverture (11)** ≥ 85% back **et** front (CI verte, seuil bloquant).
- [ ] **a11y / E2E / Lighthouse (12)** : axe-core sans violation critique/sérieuse ; parcours Playwright critiques verts ; Lighthouse Perf/A11y/BP ≥ 90, SEO ≥ 95.
- [ ] **Responsive (22)** : pas d'overflow sur les viewports cibles, écrans clés utilisables mobile→desktop.
- [ ] **Contraste (23)** : axe-core `color-contrast` OK en clair **et** sombre ; états hover/focus/disabled conformes.
- [ ] **Charge (13)** : SLO atteints (p95, taux d'erreur) sur lecture forum/tuto, écriture+upload, et SignalR (messagerie/notifs).

---

## Synthèse de recette

- [ ] Tous les blocs ci-dessus passés sur **desktop + mobile** et **clair + sombre**.
- [ ] Aucun émoji, aucun texte en dur, aucun silence sur erreur.
- [ ] Sécurité par rôle vérifiée côté **serveur** (pas seulement masquage UI).
- [ ] Tickets ouverts pour chaque case non cochée.
