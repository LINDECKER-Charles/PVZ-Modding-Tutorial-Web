# 41 · Audit SEO / Images alternatives / JSON-LD / Accessibilité — ce qui manque

> Audit transversal réalisé le 2026-06-10. Couvre 4 axes : formats d'image alternatifs réellement servis, méta SEO par page, données structurées JSON-LD (tutoriel + forum), accessibilité (WCAG 2.1 AA).
> Références amont : [02 Sharp/SEO](./02-sharp-formats-alternatifs-seo.md) · [08 Sharp assets statiques](./08-preprod-sharp-assets-statiques.md) · [09 SEO](./09-preprod-seo.md) · [12 A11y e2e/Lighthouse](./12-test-accessibilite-e2e-lighthouse.md)

## Résumé exécutif

L'infrastructure des quatre domaines est **présente et de bonne qualité** : génération de dérivés WebP/AVIF, `<picture>` répandus, services méta (`MetaService`, `ContentSeoService`, `SitemapService`), JSON-LD central rendu en SSR, et patterns d'accessibilité solides (focus trap nav, focus-visible global, libellés ARIA). Les manques sont donc **ciblés**, pas structurels. Le plus visible — « je ne vois pas les formats alternatifs en inspectant une image » — n'est pas une absence de système mais la combinaison de trois causes décrites au point 1.

Priorités, par impact décroissant :

1. AVIF jamais émis pour le contenu éditorial / leçons / galeries (le composant `responsive-image` ne sort que du WebP).
2. Vérifier la livraison serveur des `.avif`/`.webp` (MIME + 404).
3. JSON-LD absent sur Home, Curriculum et Forum-liste ; types existants enrichissables.
4. `public-profile` sans méta dynamiques (partage social générique).
5. Accessibilité : skip link absent, modale de modération sans focus trap réel, toast lien non actionnable au clavier.

---

## 1. Formats d'image alternatifs (AVIF / WebP)

### Constat
Le système **est câblé**, et largement : 208 balises `<source type="image/avif|webp">` sur 35 fichiers. Les sprites PvZ passent par des `<picture>` manuels en template (`nav-bar`, `footer`, `home`, `topic-card`, `lesson-detail`, `module-detail`, `curriculum`, `topic-detail`, `callout`, `sun-rating`, admin, etc.) ou via `spriteWebp()`/`spriteAvif()` (`services/utils/sprite-derivatives.ts`). Les 31 PNG de `public/assets/pvzf/` ont tous leurs dérivés `.avif`/`.webp`/`.480.*`/`.960.*` sur disque et dans `dist/`.

### Pourquoi « je ne vois pas les formats alternatifs »
Trois causes, par probabilité décroissante :

1. **Méthode d'inspection.** Avec `<picture>`, le navigateur choisit une `<source>` mais ne modifie jamais l'attribut `src` de l'`<img>`. Dans l'inspecteur DOM on lit toujours `…/sun.png`. Le format réellement chargé se voit dans l'onglet **Network** ou via `document.querySelector('img').currentSrc` — pas dans l'attribut `src`.
2. **Lacune AVIF du contenu éditorial.** `responsive-image.html:3` n'émet qu'une `<source type="image/webp">`. Le commentaire `responsive-image.ts:13` (« Pas d'AVIF : non généré côté back ») est **obsolète** : l'AVIF est bel et bien généré. Donc tout ce qui passe par `media-image` → `responsive-image` (contenu de leçon via `block-renderer.html:36`, galeries `media-gallery`, médias forum) sert du WebP **mais jamais d'AVIF**. Si on cherche spécifiquement de l'AVIF sur une image de leçon, on n'en trouve pas.
3. **Livraison serveur.** Si le serveur statique (Express SSR ou `back-pvzf-modding/wwwroot/public`) renvoie 404 ou un mauvais `Content-Type` sur les `.avif`/`.webp`, le navigateur ignore la `<source>` et retombe sur le PNG. À confirmer en Network (`*.480.avif` doit répondre `200` + `Content-Type: image/avif`).

### `<img>` bruts (sans formats alternatifs)
Légitimes pour l'essentiel (uploads, avatars, previews pleine résolution) : `profil.component.html:95`, `admin-user-detail.html:34`, `messaging.component.html:191/234/358`, lightbox `media-gallery.html:63`, `media-compare.html:4/6`, `image-upload.html:25`, storage-explorer. Cas optimisables : `discovery.html:55` (scope-icon dynamique, enroulable via `sprite-derivatives`) et les calques `hero-elem.html:2-6` (dérivés générés mais non servis ; composant actuellement mort, voir §4).

### Conditionnalité backend
Le `srcset` de `media-image` dépend du backend : si `MediaImage.srcset`/`width`/`height` ne sont pas renvoyés (`tutorial.model.ts:31`, peuplés par `lesson.service.ts:24` et `forum-media.service.ts:17`), on retombe sur un simple `<img>` WebP sans variantes.

### Actions
1. **Ajouter une `<source type="image/avif">` à `responsive-image.html`** (avant la source WebP) + input `srcsetAvif` ou dérivation d'URL ; corriger le commentaire `responsive-image.ts:13`. Bénéficie à tout le contenu éditorial, aux galeries et aux leçons.
2. **Vérifier la livraison serveur** des `.avif`/`.webp` (statut 200 + bon MIME) côté Express SSR et `wwwroot`.
3. (Optionnel) Envelopper `discovery.html:55` et les calques `hero-elem` via `spriteAvif/spriteWebp`.
4. **Garantir le peuplement backend** de `srcset`/`width`/`height` sur `MediaImage`.

---

## 2. Méta SEO par page

### Constat
Couverture **solide et automatique**. `index.html` ne porte volontairement aucune méta SEO ; tout est posé en SSR. `App` (`app.ts`) applique à chaque `NavigationEnd`, depuis la `data` de route (`seo()` dans `app.routes.ts`), title/description/robots/OG/Twitter pour toutes les pages, et canonical/hreflang/`og:locale:alternate` pour les pages indexables. `App` se retire (`return`) sur les routes `contentSeo: true` pour laisser `ContentSeoService` poser le canonical/hreflang exacts par langue.

`MetaService` sait poser : title, description, canonical, hreflang alternates (+ `x-default`), robots, Open Graph (`og:title/description/url/image/type/locale` + alternates), Twitter Card, JSON-LD. `ContentSeoService` orchestre le bloc complet pour module/leçon/topic, gère `indexable` (→ `noindex,nofollow` + purge) et `applyNotFound()`.

Pages de contenu à méta dynamiques : `forum/:slug` (`topic-detail.ts:172`), `tutorial/module/:slug` (`module-detail.ts:218`), `tutorial/lecon/:slug` (`lesson-detail.ts:127`). Pages auth/profil-privé/édition/admin correctement `noindex`.

### Manques
1. **`public-profile` n'injecte aucun service méta** (`public-profile.component.ts`, classe entière). `profil/:slug` reçoit un title/description **générique** identique pour tous, aucun `og:image` par avatar, aucun `og:type=profile`, aucun JSON-LD `ProfilePage`/`Person`. Route `indexable:false` (noindex) donc pas critique pour l'index, mais le partage social d'un profil affiche un visuel générique.
2. **Pas de garde SSR explicite** sur l'appel à `ContentSeoService.apply()` des pages de contenu. En SSR le rendu attend les `firstValueFrom` (`lesson-detail.ts:122`, `module-detail.ts`, `topic-detail.ts:167`), mais aucun mécanisme ne garantit que canonical/hreflang sont posés avant le flush. À sécuriser/tester.
3. **Routes admin enfants sans `data` propre** (`admin.routes.ts:20-45`) : héritent du canonical `/admin` (imprécis mais noindex, donc non bloquant).
4. **Image OG = logo générique** (`site.config.ts:8` → `/assets/pvzf/fusion-logo.png`, asset valide) plutôt qu'un visuel 1200×630 dédié. `twitter:card=summary_large_image` partout → rendu sous-optimal. Pas de `og:image:width/height/alt`.
5. **Méta de complétude absentes** au niveau service : `og:site_name`, `twitter:site`/`twitter:creator`, `og:image:alt`.

### Actions
1. Doter `public-profile` de méta dynamiques (title `{{username}} - {{site}}`, description, `og:type=profile`, `og:image=avatar` avec repli logo, JSON-LD `ProfilePage`/`Person`) ; `noindex` explicite sur 403/404.
2. Ajouter une garde/test assurant l'appel `ContentSeoService.apply()`/`applyNotFound()` avant la fin du rendu SSR.
3. Créer un asset OG dédié 1200×630 ; ajouter `og:image:width/height/alt` dans `MetaService`.
4. Compléter `MetaService` : `og:site_name`, `twitter:site`/`twitter:creator`.

---

## 3. Données structurées JSON-LD

### Constat
Mécanisme **central et propre**, rendu SSR. `MetaService.setJsonLd(id, data)` (`meta.service.ts:98-109`) injecte un `<script type="application/ld+json" data-seo-jsonld>` échappé (`<` → `<`). `clearJsonLd()` purge entre pages (`app.ts:88`). `ContentSeoService.apply()` (`content-seo.service.ts:118-151`) pose deux scripts par page de contenu : `content` + `breadcrumb`.

Couverture actuelle :

| Page | JSON-LD | Type schema.org |
|---|---|---|
| Leçon (`lesson-detail.ts:127`) | Oui | `TechArticle` + `BreadcrumbList` |
| Module (`module-detail.ts:218`) | Oui | `Article` + `BreadcrumbList` |
| Topic question (`topic-detail.ts:172`) | Oui | `QAPage` > `Question` + `BreadcrumbList` |
| Topic tutoriel (`topic-detail.ts:172`) | Oui | `DiscussionForumPosting` + `BreadcrumbList` |
| Home | **Non** | manque `WebSite`/`Organization`/`SearchAction` |
| Curriculum (`/tutorial`) | **Non** | manque `Course`/`ItemList`/`BreadcrumbList` |
| Forum-liste (`/forum`) | **Non** | manque `BreadcrumbList`/`ItemList` |
| Autres statiques | **Non** | — |

### Manques
1. **Home** sans `WebSite`/`Organization`/`SearchAction` (sitelinks search box) — manque total.
2. **Curriculum** et **Forum-liste** sans JSON-LD ni breadcrumb.
3. **Module = `Article` générique** alors que `Course` (avec `hasPart` depuis `module.lessons`) serait plus juste ; données disponibles mais non transmises (`content-seo.service.ts:211-219`).
4. **Leçon = `TechArticle`** sans `timeRequired` (depuis `readingMinutes`), `educationalLevel` (difficulté), ni `isPartOf` le module parent (`lesson.moduleSlug` pourtant dispo, `lesson-detail.ts:145`).
5. **Forum** : `DiscussionForumPosting`/`QAPage` sans `interactionStatistic` (score/votes), `commentCount`, ni `acceptedAnswer` pour les questions résolues (`topic.acceptedAnswerId` existe).

### Actions
1. JSON-LD global `WebSite` + `Organization` + `SearchAction` (pointant `/<lang>/search?q={search_term_string}`), posé une fois au bootstrap (nouveau `SiteSeoService` ou dans `App` hors condition `contentSeo`).
2. `BreadcrumbList` (+ `ItemList` optionnel) sur Curriculum et Forum-liste.
3. Module → `Course` enrichi (`hasPart`, `inLanguage`) ; Leçon → ajouter `timeRequired`/`educationalLevel`/`isPartOf` ; transmettre les champs nécessaires via `ContentSeoInput`.
4. Forum → `interactionStatistic`, `commentCount`, `acceptedAnswer`.

---

## 4. Accessibilité (WCAG 2.1 AA)

### Constat
Niveau **globalement très bon**. Tests e2e axe-core (WCAG 2.1 A/AA, impacts critical+serious bloquants) sur `home`/`about`/`login`/`register`, contraste vérifié en thème clair ET sombre. Bonnes pratiques constatées : sprites décoratives en `alt=""`/`aria-hidden`, un seul bouton-icône sans nom accessible (et c'est le backdrop volontairement masqué), nav-bar avec `aria-expanded`/`aria-controls` + focus trap réel + restauration (`nav-bar.component.ts:79-134`), modale galerie avec `cdkTrapFocus`, toasts `aria-live="polite"`, pagination exemplaire (`aria-current`), labels de formulaires associés, `<html lang>` dynamique (`language.ts:134/188`), `:focus-visible` global + 43 CSS dédiés.

### Manques
1. **Skip link absent** (WCAG 2.4.1) — `app.html` n'a aucun « aller au contenu ». Des ancres `id="main-content"` existent sur 3 pages (`about`, `legal-page`, `verify-email`) mais rien ne pointe dessus et la plupart des `<main>` n'ont pas l'id. **Manque le plus structurant.**
2. **Modale de modération sans focus réel** (`moderation-modal.ts`) : malgré le commentaire, pas de focus initial, pas de focus trap (Tab sort vers l'arrière-plan), pas de restauration ; Escape posé sur un backdrop non focusable (`moderation-modal.html:2`) donc inopérant tant que le focus n'est pas déjà dedans. WCAG 2.4.3 / 2.1.2.
3. **Toast avec lien non actionnable au clavier** (`toast-container.component.html:3-10`) : `<article (click)>` cliquable sans `tabindex`/`role`/keydown. WCAG 2.1.1.
4. **`hero-elem`** (composant actuellement mort, non rendu) : 5 `<img>` sans `alt` et `<div (click)>` non focusable. À corriger ou supprimer avant toute réactivation.
5. **`role="menu"` sans pattern menu complet** (`nav-menu.component.html:18`, `notification-bell.component.html:24`) : rôle posé mais pas de `menuitem`/navigation flèches. Incohérence mineure.
6. **`<h1>`/`<main>` à vérifier** sur les pages hors e2e (forum, tutorial, contact) — garantir un seul `<h1>` + un `<main>` par vue.
7. **Couverture e2e partielle** : forum, tutorial, pages authentifiées, admin et modales **ne sont pas scannés** par axe-core.

### Actions (priorisées)
- **P1** : skip link dans `app.html` + `id="main-content"` généralisé ; corriger le focus de `moderation-modal.ts` (calquer sur `translation-source-modal.ts`).
- **P2** : rendre le toast-lien actionnable au clavier ; traiter ou supprimer `hero-elem`.
- **P3** : rationaliser les `role="menu"` ; étendre les e2e axe-core à forum/tutorial/contact + tests ciblés sur les modales et la nav drawer.

---

## Critères d'acceptation de la remédiation

- Une image de leçon sert de l'AVIF (vérifié en Network/`currentSrc`), pas seulement du WebP.
- Les `.avif`/`.webp` statiques répondent 200 avec le bon `Content-Type`.
- Home, Curriculum et Forum-liste exposent un JSON-LD valide (testé au Rich Results Test) ; `public-profile` a des méta de partage propres.
- Un skip link fonctionne au clavier ; la modale de modération piège et restitue le focus.
- Les e2e axe-core couvrent forum + tutoriel sans régression critical/serious.
