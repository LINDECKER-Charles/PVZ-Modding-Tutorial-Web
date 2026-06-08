# Assets à générer — Site tutoriel de modding *PvZ Fusion*

> 📦 **Déplacé hors racine** — document de **référence** (production d'assets), pas une tâche à exécuter. Conservé ici. Déplacé le 2026-06-08.

> Liste de production des assets graphiques du site. Complète la [charte graphique](./charte-graphique.md).
> Prompts en **anglais** (meilleurs résultats en génération IA). Style commun à injecter dans chaque prompt :

> **STYLE COMMUN (à coller dans chaque prompt) :**
> *Plants vs. Zombies cartoon style, hand-painted gouache look, thick dark outlines, bold saturated colors, soft drop shadow, playful sunny suburban lawn-defense aesthetic, game asset, transparent background unless stated.*

**Palette de référence à mentionner si besoin :** vert pelouse `#A7D94A`/`#4A8B2C`, soleil/fusion `#FDB827`/`#E8A317`, bois `#6E4A2A`, parchemin `#F4E7C8`, encre `#3A2A1A`.

**Légende priorité :** 🔴 P1 = indispensable au lancement · 🟡 P2 = important · 🟢 P3 = bonus/finition.

---

## 1. Identité & marque

| # | Asset | Prio | Format | Dimensions | Usage |
|---|---|---|---|---|---|
| 1 | Logo / wordmark du site | 🔴 P1 | SVG + PNG | ~1200×400 | Header, hero, partage social |
| 2 | Logo compact (icône seule) | 🔴 P1 | SVG | 512×512 | Header mobile, favicon source |
| 3 | Favicon | 🔴 P1 | SVG + PNG + ICO | 16/32/64/180 | Onglet navigateur, PWA |
| 4 | Symbole Fusion ☯️ | 🔴 P1 | SVG | 256×256 | Séparateurs, badges, accents |
| 5 | Bannière Open Graph (partage) | 🟡 P2 | PNG | 1200×630 | Aperçu réseaux/Discord |

**Prompts**

1. *Logo wordmark :* `Bold cartoon game logo wordmark reading "[NOM DU SITE]", chunky condensed letters, cream fill with thick black outline, slight upward arc, a small glowing yin-yang fusion symbol replacing one letter dot and a smiling sun above. [STYLE COMMUN]`
2. *Logo compact :* `App icon: a green leaf and a golden sun fused into a yin-yang inside a rounded square badge, thick outline, glossy. [STYLE COMMUN]`
3. *Favicon :* `Minimal favicon, a sun fused with a green leaf, thick outline, ultra-readable at 32px. [STYLE COMMUN]`
4. *Symbole Fusion :* `Stylized yin-yang made of one green leaf half and one golden sun half, glowing seam between them, clean game icon. [STYLE COMMUN]`
5. *OG banner :* `Wide social share banner, sunny suburban lawn, site logo centered, hybrid plant mascot peeking, empty safe margins. [STYLE COMMUN]`

---

## 2. Mascotte & personnages

| # | Asset | Prio | Format | Dimensions | Usage |
|---|---|---|---|---|---|
| 6 | Mascotte — plante hybride (pose principale) | 🔴 P1 | PNG transparent | ~1000×1000 | Hero, 404, états vides |
| 7 | Mascotte — variantes d'expression (×3) | 🟢 P3 | PNG transparent | 1000×1000 | Réactions (succès, erreur, réflexion) |
| 8 | Zombie sympa (clin d'œil) | 🟡 P2 | PNG transparent | ~900×1000 | Footer, sections « pièges » |
| 9 | Soleil collectible (avec petit visage) | 🔴 P1 | SVG/PNG | 256×256 | Puces, jauges, monnaie de difficulté |
| 10 | Golden Bean (pièce premium) | 🟡 P2 | SVG/PNG | 256×256 | Pro-tips, étapes complétées |

**Prompts**

6. `A friendly fused hybrid plant mascot, half peashooter half sunflower, glowing golden fusion aura, big expressive cartoon eyes, waving hello, front view. [STYLE COMMUN]`
7. `Same hybrid plant mascot, three expressions: cheering/success, worried/error, thinking with a lightbulb. Consistent character sheet. [STYLE COMMUN]`
8. `A goofy harmless cartoon zombie peeking and waving, grey-green skin, tattered brown clothes, non-scary, comedic. [STYLE COMMUN]`
9. `Glowing cartoon sun token with a subtle friendly smile, golden radial gradient, thick outline. [STYLE COMMUN]`
10. `Shiny golden bean coin with a small sprout, premium game currency icon, thick outline. [STYLE COMMUN]`

---

## 3. Cadres & habillage UI (idéalement en 9-slice / SVG étirable)

| # | Asset | Prio | Format | Dimensions | Usage |
|---|---|---|---|---|---|
| 11 | Cadre seed packet (vide) | 🔴 P1 | SVG/PNG 9-slice | 400×560 | Cartes de tutoriels |
| 12 | Bandeau de coût (sous le sachet) | 🟡 P2 | SVG | 400×120 | Difficulté/durée des tutos |
| 13 | Panneau de bois (en-tête de section) | 🔴 P1 | PNG/SVG 9-slice | 1200×300 | Titres de section, encarts |
| 14 | Petit panneau / pancarte (callouts) | 🟡 P2 | SVG 9-slice | 600×200 | Avertissements, notes |
| 15 | Pastille ronde contourée (icônes de callout) | 🟡 P2 | SVG | 128×128 | Conteneur d'icône info/danger |
| 16 | Badge état Argent (verrouillé) | 🟡 P2 | SVG | 128×128 | Étape à faire |
| 17 | Badge état Or (complété, avec ☯️) | 🟡 P2 | SVG | 128×128 | Étape terminée |
| 18 | Ruban / liseré de mise en avant | 🟢 P3 | SVG | variable | « Nouveau », « Recommandé » |

**Prompts**

11. `Empty seed packet UI frame, wooden tan border, paper label area in the middle, small sun-cost banner slot at the bottom, front-facing, flat game UI, 9-slice friendly straight edges. [STYLE COMMUN]`
12. `Small wooden cost banner ribbon for a seed packet bottom, blank center for a number, hand-painted. [STYLE COMMUN]`
13. `Hand-painted wooden sign board header, two posts and rope, blank center panel for a title, wide. [STYLE COMMUN]`
14. `Small wooden picket sign / placard, blank center, for a short callout note. [STYLE COMMUN]`
15. `Round outlined badge bubble, blank center for an icon, sticker style, thick outline. [STYLE COMMUN]`
16. `Locked state badge, silver/grey metallic, small padlock, thick outline. [STYLE COMMUN]`
17. `Completed state badge, golden, a small glowing yin-yang fusion symbol in the center, thick outline. [STYLE COMMUN]`
18. `Cartoon ribbon banner for a corner tag (e.g. "NEW"), golden, thick outline. [STYLE COMMUN]`

---

## 4. Textures & fonds (seamless / tileable)

| # | Asset | Prio | Format | Dimensions | Usage |
|---|---|---|---|---|---|
| 19 | Pelouse en damier (tileable) | 🔴 P1 | PNG tileable | 512×512 | Séparateurs, footer |
| 20 | Parchemin (texture subtile, tileable) | 🔴 P1 | PNG tileable | 1024×1024 | Fond de contenu |
| 21 | Veinage de bois (tileable) | 🟡 P2 | PNG tileable | 1024×1024 | Cadres, navbar, panneaux |
| 22 | Ciel jour (dégradé + nuages doux) | 🔴 P1 | PNG/SVG | 1920×600 | Fond du hero |
| 23 | Ciel nuit/brouillard (variante) | 🟢 P3 | PNG/SVG | 1920×600 | Sections « niveaux avancés » |
| 24 | Halo/grain doré de fusion (overlay) | 🟡 P2 | PNG transparent | 1024×1024 | Zones de mise en avant |

**Prompts**

19. `Seamless tileable top-down cartoon lawn, alternating light and dark green stripes (#A7D94A / #8DC63F), hand-painted, no seams. [STYLE COMMUN] (no transparent bg)`
20. `Seamless subtle aged parchment paper texture, warm cream (#F4E7C8), very faint grain, light enough for body text on top. (no transparent bg)`
21. `Seamless warm brown wood grain texture (#6E4A2A), hand-painted cartoon planks. (no transparent bg)`
22. `Bright sunny day sky gradient, light blue top to pale blue bottom, a few soft fluffy cartoon clouds, wide banner. (no transparent bg)`
23. `Night/foggy sky gradient, deep blue-violet, faint moon and mist, wide banner. (no transparent bg)`
24. `Soft golden glow and sparkle overlay, radial light, transparent background, for highlighting sections. [STYLE COMMUN]`

---

## 5. Illustrations de section (bandeaux)

| # | Asset | Prio | Format | Dimensions | Usage |
|---|---|---|---|---|---|
| 25 | Hero — pelouse de banlieue ensoleillée | 🔴 P1 | PNG large | 2400×1000 | Page d'accueil |
| 26 | Silhouette footer (maison + zombie) | 🟡 P2 | PNG transparent | 2400×400 | Bas de page |
| 27 | Illustration « première mod » (avant/après) | 🟡 P2 | PNG | 1600×900 | Intro du tuto débutant |
| 28 | Illustration « outils requis » | 🟢 P3 | PNG | 1600×900 | Page setup/outils |
| 29 | Visuel concept « Fusion » (2 cartes → 1) | 🟡 P2 | PNG/SVG | 1600×900 | Séparateur identitaire |
| 30 | Visuel 404 (mascotte perdue) | 🟢 P3 | PNG | 1200×900 | Page d'erreur |

**Prompts**

25. `Sunny suburban backyard lawn-defense scene, bright blue sky, picket-fence house, checkerboard grass, daytime, wide cinematic banner, empty foreground space for a title overlay. [STYLE COMMUN] (no transparent bg)`
26. `Cartoon suburban house silhouette with a goofy zombie peeking from behind, lawn foreground, wide footer strip. [STYLE COMMUN]`
27. `Split before/after illustration: plain game on the left, modded game with a new glowing plant on the right, a golden fusion seam down the middle. [STYLE COMMUN]`
28. `Flat-lay of modding tools as cartoon game items: a wrench, a code window, a gear, a download cloud, arranged on a wooden table. [STYLE COMMUN]`
29. `Two seed-packet cards sliding together and merging into one glowing hybrid card, yin-yang fusion symbol, motion feel. [STYLE COMMUN]`
30. `Lost hybrid plant mascot scratching its head next to a "404" wooden sign, empty lawn. [STYLE COMMUN]`

---

## 6. Jeu d'icônes (style unifié, contour épais)

| # | Asset | Prio | Format | Dimensions | Usage |
|---|---|---|---|---|---|
| 31 | Pack icônes UI principal | 🔴 P1 | SVG set | 64×64 chacune | Navigation, callouts, listes |
| 32 | Curseur gant (Glove) | 🟢 P3 | PNG/CUR | 32×32 | Curseur immersif (option) |
| 33 | Curseur graine (hover) | 🟢 P3 | PNG/CUR | 32×32 | Survol éléments « plantables » |

**Icônes du pack #31 (cohérentes) :** soleil ☀️, graine/pousse 🌱, cervelle 🧠, golden bean 🫘, almanach 📜, gant 🪴, copier (code), check (succès), alerte (danger), flèche, menu burger, lien externe, Discord, GitHub.

**Prompts**

31. `Set of cartoon game UI icons in one consistent style (thick dark outline, flat saturated fill, soft shadow): sun, seed sprout, brain, golden bean coin, almanac book, gardening glove, copy, checkmark, warning, arrow, hamburger menu, external link, Discord, GitHub. Uniform grid, transparent background. [STYLE COMMUN]`
32. `Cartoon gardening glove cursor pointer, thick outline, small. [STYLE COMMUN]`
33. `Single cartoon seed cursor, thick outline, small. [STYLE COMMUN]`

---

## Ordre de production conseillé

1. **Sprint 1 (lancement) — tous les 🔴 P1 :** logo (1,2,3), symbole fusion (4), mascotte (6), soleil (9), cadre seed packet (11), panneau bois (13), textures pelouse + parchemin (19,20), ciel jour (22), hero (25), pack d'icônes (31).
2. **Sprint 2 — les 🟡 P2 :** OG banner, zombie, golden bean, bandeaux/badges, bois, halo de fusion, illustrations avant/après et concept fusion, silhouette footer.
3. **Sprint 3 — les 🟢 P3 (finition) :** expressions de mascotte, ciel nuit, 404, curseurs, rubans.

---

## Rappels de production

- **Cohérence avant tout :** générer le **pack d'icônes (#31) en une seule fois** pour garantir un style homogène ; idem pour les variantes de mascotte.
- **9-slice :** pour les cadres/panneaux étirables (11, 13, 14), garder des **bords droits** et un centre neutre pour pouvoir les redimensionner en CSS sans déformation.
- **Vectoriser** ce qui doit rester net à toutes tailles (logos, icônes, symbole fusion, badges) → SVG.
- **Poids web :** exporter les PNG en taille raisonnable + compresser (TinyPNG/`oxipng`) ; préférer SVG/WebP quand possible.
- **Légal :** assets **originaux inspirés** de la DA — ne pas réutiliser de sprites officiels PopCap/EA. Mention « Fan project — non affilié » en footer.

---

*Fan project — non affilié à PopCap Games ou Electronic Arts.*
