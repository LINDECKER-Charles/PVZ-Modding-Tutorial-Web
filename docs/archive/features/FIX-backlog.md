# FIX — Backlog de corrections (équivalent feature)

> Lot de corrections transverses à traiter comme **une feature à part entière**. Chaque entrée a été investiguée (cause racine + correction). À cocher au fur et à mesure.
>
> Réf. : [diagramme](../plans/diagramme-dependances.md) · [plan global](../plans/PLAN-IMPLEMENTATION-GLOBAL.md)

## Principe directeur — ERGONOMIE & DESIGN (non négociable)

Beaucoup de fonctionnalités ont été faites « à l'arrache ». **Avant de cocher une correction, elle doit être propre, ergonomique et cohérente avec la charte** — pas juste fonctionnelle. Le PO ne veut pas avoir à repasser derrière. Règles :

1. **JAMAIS d'émoji.** On utilise exclusivement des **SVG inline** (`stroke="currentColor"`, thémables clair/sombre) ou les **sprites PvZ** (`assets/pvzf/*.png`). Cette règle est ajoutée au `CLAUDE.md` du repo.
2. **Cohérence visuelle** : réutiliser les composants partagés (cf. [24 Design-system](24-design-system-composants-partages.md)) — `PageHead`, `EmptyState`, `ErrorState`, skeletons, `Pagination`, `RoleTag` — plutôt que du markup ad hoc.
3. **Feedback utilisateur systématique** : tout échec (conflit, erreur réseau, validation) doit produire un message clair **inline** + toaster, jamais un silence.
4. **i18n** : aucun texte en dur ; clés dans tous les fichiers de langue.
5. **a11y** : focus visible, labels, navigation clavier, `alt`/`aria` corrects.

---

## FIX-1 · [rouge] CRITIQUE — Restaurer 3 fichiers tronqués (corrige logs + média)

**Symptôme** : (a) « network error » au téléchargement des logs admin ; (b) impossible de visualiser les images uploadées (forum/tuto/messages).

**Cause racine (commune)** : trois fichiers ont des modifications **non committées** dans le working tree qui les ont **tronqués**. Les versions committées (HEAD) sont correctes et complètes.

- `back-pvzf-modding/Program.cs` — coupé vers la ligne 187 (au milieu d'un `AddScoped`). Tout le pipeline HTTP a disparu : `builder.Build()`, `UseStaticFiles`, `UseCors`, `MapControllers`, `app.Run()`. En particulier la boucle qui sert les médias :
  ```csharp
  foreach (var mediaFolder in new[] { "forum-media", "lesson-media" })
      app.UseStaticFiles(new StaticFileOptions {
          FileProvider = new PhysicalFileProvider(.../uploads/<mediaFolder>),
          RequestPath = $"/uploads/{mediaFolder}",
      });
  ```
  → sans ça, `GET /uploads/forum-media/x.webp` renvoie 404 → image cassée.
- `front-pvzf-modding/src/app/services/request/api-endpoints.ts` — coupé vers la ligne 133, **bloc `admin:` supprimé** (dont `logsDownload`, `storage`, etc.) → `API.admin` devient `undefined`.
- `front-pvzf-modding/src/app/services/request/admin/admin-request.ts` — méthode `downloadLogs()` (+ helpers `filenameFromDisposition`/`triggerDownload`) supprimée → l'appel du bouton échoue (« network error »).

**Correction** :
1. `git diff` sur ces 3 fichiers pour vérifier qu'aucune modification légitime n'y est mêlée.
2. Restaurer les versions HEAD : `git checkout -- back-pvzf-modding/Program.cs front-pvzf-modding/src/app/services/request/api-endpoints.ts front-pvzf-modding/src/app/services/request/admin/admin-request.ts` (ou réintégrer manuellement).
3. Vérifier après restauration : démarrage backend OK, `GET /uploads/forum-media/...` 200, téléchargement des logs OK.

**Acceptation** : backend démarre ; images uploadées visibles ; téléchargement des logs fonctionnel. *(Les features « logs » et « service des médias » étaient en réalité déjà implémentées — il n'y a pas de bug logique, seulement des fichiers cassés.)*

- [x] Fait

---

## FIX-2 · Purge des émojis → SVG / sprites

**Demande PO** : on n'utilise **jamais** d'émoji. Retirer en priorité l'émoji **dossier** (U+1F4C2) et **œil** (U+1F441) dans les posts, et plus largement nettoyer tout le front.

**État** : aucun composant `app-icon` ni librairie d'icônes. On utilise déjà : sprites `assets/pvzf/*.png` + **SVG inline** `stroke="currentColor"` + quelques glyphes géométriques monochromes (`▲ ▾ ✕ ← →`, tolérés car neutres et thémables).

**Occurrences à corriger (émojis colorés)** :

| Fichier:ligne | Émoji | Usage | Remplacement suggéré |
|---|---|---|---|
| `forum/topic-detail/topic-detail.html:123` | U+1F4C2 dossier | préfixe catégorie | sprite `panneau.png` (déjà utilisé ailleurs pour la catégorie → cohérence) |
| `forum/topic-card/topic-card.html:107` | U+1F441 œil | compteur de vues | SVG « eye » inline |
| `forum/topic-detail/topic-detail.html:89` | U+1F441 œil | compteur de vues | SVG « eye » inline |
| `forum/topic-card/topic-card.html:37` | U+1F525 | badge Hot | badge texte/sprite |
| `forum/topic-detail/topic-detail.html:107` | U+1F525 | badge Hot | idem |
| `forum/topic-detail/topic-detail.html:28,106` | U+1F648 | voile/badge « masqué » | SVG « eye-off » |
| `forum/topic-detail/topic-detail.html:185` | U+1F516 | bouton bookmark | SVG « bookmark » |
| `forum/topic-detail/topic-detail.html:190` | ⚑ | bouton signaler | SVG « flag » |
| `shared/image-upload/image-upload.html:14` | U+1F5BC | dropzone upload | SVG « image » |
| `shared/markdown-editor/markdown-editor.ts:117-118` | U+1F517 U+1F5BC | barre markdown (lien/image) | SVG inline |
| `shared/translation-switcher/translation-switcher.html:27` | U+1F310 | bannière traduction | SVG « globe » |
| `tutorial/lesson-detail/lesson-detail.html:129,138` | U+1F4AC | commentaires / discuter | sprite `bubble.png` |
| `tutorial/lesson-editor/lesson-editor.html:29` | U+1F310 | lien traduction | SVG « globe » |
| `tutorial/lesson-version-history/lesson-version-history.html:2` | U+1F558 | historique | SVG « clock » |
| `tutorial/module-detail/module-detail.html:101` | U+1F310 | traduction | SVG « globe » |
| `services/user/messaging-store.service.ts:17` | U+1F4F7 | token aperçu image MP | libellé i18n + icône |

**À arbitrer (PO)** : le symbole **yin-yang (yin-yang « Fusion »)** est un élément **identitaire** de la charte (badge solution, séparateur `fusion-sep`, badges « Fused »). Ce n'est pas un émoji parasite → **garder tel quel** ou le convertir en **asset/SVG dédié** (recommandé pour le rendu constant cross-plateforme). Décision PO requise.

**À nettoyer aussi** : émojis dans des **commentaires de code** (`hero-elem.ts`, `auth-interceptor.ts`, `page-head.ts`…) — cosmétique, non rendu, mais à purger pour cohérence.

**Recommandation** : créer un petit **composant/jeu de SVG partagé** (eye, eye-off, bookmark, flag, image, link, globe, clock) plutôt que coller du SVG inline répété (cf. [24](24-design-system-composants-partages.md)).

- [x] Fait

---

## FIX-3 · Gestion utilisateur (admin) — onglets « Questions » + « Messages » & conversations cliquables

**Symptôme** : deux onglets nommés « Messages » sur la fiche utilisateur admin.

**Cause racine** : ce ne sont pas deux onglets de MP. L'onglet « Contributions » (sujets + commentaires, endpoint `GET /api/admin/users/{id}/content`) est **mal libellé** : tout le bloc i18n `userContent.*` est traduit « Messages » (`fr.json:851-873`). Le vrai onglet MP (`admin.moderation.messages.*`) est correct.

**Corrections** :

1. **Renommer** (i18n seul, aucune modif TS/HTML) dans les 8 fichiers `front/public/assets/i18n/*.json` : `userContent.tab` → « Questions », `userContent.title` → « Questions et commentaires », et retirer « message » des libellés `loading`/`empty`/`confirmDeletePrompt`.
2. **MP en conversations cliquables** (au lieu de messages en vrac) :
   - *Back* : nouvel endpoint `GET /api/admin/users/{userId}/conversations` (policy modération + `GuardInspectAsync` + audit) → DTO `AdminUserConversationItem { conversationId, otherParticipant*, lastMessageBody, lastMessageAt, messageCount }`. Détail via `GET /api/admin/users/{userId}/conversations/{conversationId}/messages` (inclure les messages **reçus** aussi, pas seulement envoyés).
   - *Front* : `admin-moderation.model.ts` (+ DTO), `api-endpoints.ts` (`userConversations`), `admin-request.ts` (`getUserConversations`), `admin-user-detail` : l'onglet « Messages » liste les conversations → clic → panneau détail. Conserver le `privacyNotice` RGPD. Réutiliser la grille/pagination existantes.

**Lien** : recoupe [20 Modération MP+images](20-moderation-messages-images-utilisateur.md) et [30 Refonte Messagerie](30-refonte-messagerie.md).

- [x] Fait

---

## FIX-4 · Stockage admin — visualiser les images stockées

**État** : le panneau Stockage (poids `wwwroot`, [feature 19](19-admin-poids-wwwroot.md)) **existe et fonctionne** (stats agrégées : total, par dossier, par extension, top 20). Mais **aucune visualisation d'image**.

**Correction** :
- *Back* : `GET /api/admin/storage/images?folder=...&page=&pageSize=` (policy admin) → énumère les fichiers image (`.png/.jpg/.jpeg/.webp/.gif`) d'un dossier, **anti-path-traversal** (rester sous `wwwroot`), pagination, tri date desc. DTO `StorageImageItem { relativePath, url, bytes, lastModifiedUtc }`. Pour `uploads/messages` (hors arbo statique) : passer par l'endpoint média gaté ou exclure du panneau.
- *Front* : sous chaque dossier (ou via sélecteur), bouton « Visualiser les images » → grille de **miniatures** (`loading="lazy"`) + lien plein format, nom + poids, pagination. La grille `media-grid`/`media-card` existe déjà (`admin-user-detail.html`) — la réutiliser.

- [x] Fait

---

## FIX-5 · Édition de module — ergonomie

**Symptômes / causes** (`tutorial/module-editor/`) :

1. **« Lier par slug » = élément technique non-ergonomique.** Le bloc `translation-link` demande à l'utilisateur de **taper le slug** d'un autre module (slug auto-généré avec suffixe aléatoire `-a3f9` qu'il ne peut pas connaître).
   → **Remplacer** par un **sélecteur/autocomplete** de modules candidats (recherche par titre, filtrés langue ≠ courante et hors groupe), **ou supprimer** ce bloc au profit du seul « créer une traduction ». Ne jamais demander un slug à l'utilisateur.
2. **Brouillons multilingues reliés peu lisibles.** Le panneau traductions n'apparaît qu'en édition, ne rappelle pas la langue courante, et n'indique pas clairement « ces N versions sont reliées ».
   → Rendre la **création d'un brouillon dans une autre langue** simple et évidente ; afficher un **badge de groupe** + drapeaux des versions reliées (y compris « aucune version liée — créez-en une ») ; rappeler la langue du module en cours.
3. **Conflit / erreur « ne passe rien ».** Les endpoints `createTranslation`/`linkTranslation` renvoient des **400** ; le front teste `if (!res.success)` (code **mort**, car un 400 part dans le `catch`). Le message back arrive bien via `error.error.message` mais **uniquement en toaster**, pas en **feedback inline**.
   → Afficher l'erreur **inline** sous le champ concerné (déjà traduit / même langue / introuvable), retirer le `if (!res.success)` mort.
4. **Détail module orphelin.** La route `tutorial/module/:slug` → `ModuleDetailComponent` **existe déjà**, mais le **titre du module n'est pas cliquable** dans le curriculum → la page n'est atteignable que par URL directe.
   → Rendre le **titre du module cliquable** vers `tutorial/module/:slug` (curriculum + liste de traductions du panneau), pour qu'« on clique dessus pour voir le détail ».

**Lien** : recoupe [27 Hub tutoriel](27-refonte-hub-tutoriel.md), [28 Détail module](28-page-detail-module.md) (composant déjà présent → ici on le rend accessible + ergonomique) et [06 Multilingue](06-tutoriels-multilingues.md).

- [x] Fait

---

## Récapitulatif

| # | Fix | Type | Priorité |
|---|-----|------|----------|
| FIX-1 | Restaurer 3 fichiers tronqués (logs + média) | back+front | [rouge] critique |
| FIX-2 | Purge émojis → SVG/sprites + règle CLAUDE.md | front | haute |
| FIX-3 | Onglets « Questions »+« Messages » & conversations cliquables | front (+back) | moyenne |
| FIX-4 | Stockage : visualiser les images | back+front | moyenne |
| FIX-5 | Ergonomie édition module (slug, brouillons reliés, feedback, lien détail) | front (+back léger) | haute |

**Rappel** : chaque fix n'est « fait » que s'il est **propre, ergonomique, sans émoji, traduit et accessible**.
