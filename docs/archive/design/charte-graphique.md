# Charte graphique — Site tutoriel de modding *PvZ Fusion*

> **Déplacé hors racine** — document de **référence** (DA / design tokens), pas une tâche à exécuter. Source de vérité pour le design. Déplacé le 2026-06-08.

> Document de référence pour la conception du site. Destiné à être lu et appliqué par **Claude (Design)** pour produire une interface qui colle à fond à la direction artistique de *Plants vs. Zombies: Fusion*.
>
> **Version :** 1.0 · **Langue du site :** anglais · **Langue de la charte :** français
> **Périmètre :** site statique de documentation/tutoriels (modding BepInEx + CustomizeLib, C#).

---

## 0. Comment utiliser ce document

Cette charte est **prescriptive et exploitable directement**. Elle contient :

- une **intention de marque** (section 1 à 3) pour comprendre *l'esprit* avant de coder ;
- des **design tokens** exhaustifs (couleurs, typo, espacements, rayons, ombres) en sections 4 à 8 ;
- des **specs de composants** prêtes à transcrire en HTML/CSS (section 9) ;
- une **voix éditoriale** (section 10) ;
- des **animations** et règles d'**accessibilité** (sections 11–12) ;
- une **liste d'assets à générer** avec prompts (section 13) ;
- un **bloc de tokens récapitulatif** copiable (`:root` CSS + JSON) en section 14 ;
- des **règles do/don't** en section 15.

Quand un choix est laissé ouvert, suivre l'option marquée **« par défaut »**.

---

## 1. L'intention : capturer la DA de *PvZ Fusion*

*Plants vs. Zombies: Fusion* est un jeu fan-made (développeur chinois **LanPiaoPiao / Green Fly**, sous Unity, depuis mai 2024). Il reprend **la base visuelle du tout premier *Plants vs. Zombies* (2009)** — la défense de pelouse en plein jour, banlieue pavillonnaire, plantes et zombies peints à la main façon cartoon — et y greffe sa **mécanique signature : la fusion de plantes** (on glisse une plante sur une autre pour créer une hybride, avec ses propres sprites et animations ; 474 fusions au compteur en V3.5).

La DA à reproduire tient donc en deux couches :

1. **Le socle « lawn defense » classique** : lumineux, chaleureux, ludique, légèrement kitsch-banlieue, peint à la gouache, contours épais, ombres franches.
2. **La surcouche « Fusion »** : l'idée de **deux éléments qui n'en font qu'un**, symbolisée dans le jeu par le **yin-yang (yin-yang)**, par les tiers **Argent → Or** (Golden Bean) et par les sprites hybrides lumineux. C'est le fil rouge qui distingue Fusion du PvZ d'origine — et **ce sera le fil rouge graphique du site**.

> **Mantra de la charte :** *« Pelouse ensoleillée + énergie de fusion dorée. »*

---

## 2. Personnalité de marque

| Axe | On vise | On évite |
|---|---|---|
| Ton visuel | Ludique, généreux, cartoon, ensoleillé | Plat, corporate, minimaliste froid |
| Matière | Peint main, bois, parchemin, relief | Flat design pur, gradients SaaS |
| Énergie | Pêchue, rebondissante, vivante | Statique, sévère |
| Lisibilité | Limpide (c'est un site de doc !) | Surchargé au point de gêner la lecture du code |

**Mots-clés directeurs :** ensoleillé · pelouse · cartoon peint · contours épais · bois & parchemin · soleil doré · fusion · hybride · rebond · ludique mais clair.

**Références visuelles canoniques** (à garder en tête, pas à copier servilement) :
- L'écran de pelouse PvZ1 (damier vert clair / vert foncé, ciel bleu jour).
- Les **seed packets** (sachets de graines) : cadre bois/tan, portrait de plante, coût en soleil en bas.
- L'**almanach** (parchemin vieilli, fiches descriptives).
- Le **soleil** doré collectible.
- La signalétique en **panneaux de bois peints**.
- Les **zombies** peau gris-vert, vêtements brun déchiré.
- Le symbole **yin-yang Fusion** et les plantes **dorées** (Golden Bean).

---

## 3. Le concept directeur « Fusion » (fil rouge à exploiter partout)

La dualité « deux → un » doit infuser le design du site :

- **Dualité chromatique :** le vert pelouse (les plantes / le contenu) rencontre l'or de fusion (l'action / la mise en avant). Tout élément « actif » ou « premium » bascule vers l'or.
- **Mécanique « avant / après » :** parfait pour un site de tuto. Montrer un *avant* (code/jeu de base) → *après* (mod appliqué) avec une transition de fusion (glow doré, symbole yin-yang).
- **Progression Argent → Or :** réutiliser cette grammaire pour les états (étape verrouillée = grisé/argent, étape complétée = dorée).
- **Le glissé-fusion :** la métaphore d'interaction « je glisse A sur B » peut inspirer hovers et transitions (deux cartes qui se rapprochent, halo de fusion).

---

## 4. Palette de couleurs

Toutes les couleurs sont fournies en hex, avec rôle et usage. Les noms de tokens sont en anglais (convention CSS/JS).

### 4.1 Couleurs primaires — la pelouse

| Token | Hex | Rôle |
|---|---|---|
| `--lawn-light` | `#A7D94A` | Bande claire du damier de pelouse |
| `--lawn-dark` | `#8DC63F` | Bande foncée du damier |
| `--leaf` | `#4A8B2C` | Vert feuillage — boutons, accents pleins |
| `--leaf-deep` | `#356B1E` | Vert profond — contours, ombres de boutons verts |
| `--leaf-bright` | `#7ED957` | Vert vif — survols, halos de plante saine |

### 4.2 Couleur signature — l'énergie de fusion (or)

| Token | Hex | Rôle |
|---|---|---|
| `--sun` | `#FDB827` | **Soleil / accent principal d'action.** CTA, liens importants, mise en avant |
| `--sun-core` | `#FFC81F` | Cœur lumineux du soleil (centre de dégradés) |
| `--sun-deep` | `#F59E1B` | Bord/ombre du doré, contours de boutons or |
| `--sun-glow` | `#FFE89A` | Halo pâle, lueurs de fusion, fonds de survol doux |
| `--gold-fusion` | `#E8A317` | Or « Golden Bean » — éléments premium / complétés |

### 4.3 Ciel & fonds

| Token | Hex | Rôle |
|---|---|---|
| `--sky-top` | `#7FCBEE` | Haut du ciel jour (dégradé hero) |
| `--sky-bottom` | `#CFefFB` | Bas du ciel jour |
| `--parchment` | `#F4E7C8` | **Fond de contenu principal** (parchemin clair, lisible) |
| `--parchment-deep` | `#EAD7A8` | Parchemin plus chaud — cartes, encarts |
| `--cream` | `#FFF8E7` | Surface la plus claire — zones de lecture, blocs |

### 4.4 Bois & matières (cadres, signalétique)

| Token | Hex | Rôle |
|---|---|---|
| `--wood` | `#6E4A2A` | Bois des panneaux/cadres de seed packet |
| `--wood-dark` | `#5A3C22` | Ombre du bois, contours |
| `--wood-tan` | `#C9A06B` | Bois clair / liseré de sachet |

### 4.5 Camp des zombies (contrastes, danger, sections « avancé »)

| Token | Hex | Rôle |
|---|---|---|
| `--zombie-skin` | `#9AA98C` | Gris-vert zombie — éléments « côté obscur », easter eggs |
| `--zombie-cloth` | `#6B5436` | Brun vêtement déchiré |
| `--brain` | `#D98AA8` | Rose cervelle — accents fun secondaires |
| `--danger` | `#D7352B` | **Rouge alerte** — erreurs, avertissements critiques |
| `--danger-deep` | `#A8241C` | Contour/ombre du rouge |

### 4.6 Nuit & brouillard (sections optionnelles « niveaux avancés »)

| Token | Hex | Rôle |
|---|---|---|
| `--night-top` | `#2A2F55` | Ciel de niveau nuit |
| `--night-bottom` | `#1E2240` | Bas de ciel nuit |
| `--fog` | `#B9C4C9` | Voile de brouillard (overlays, glassmorphism léger) |

### 4.7 Neutres & texte

| Token | Hex | Rôle |
|---|---|---|
| `--ink` | `#3A2A1A` | **Texte courant** (brun encre, sur parchemin/crème) |
| `--ink-soft` | `#6B5A45` | Texte secondaire, légendes |
| `--outline` | `#2B2117` | Contour universel des éléments cartoon (≈ noir chaud) |
| `--paper-white` | `#FFFFFF` | Texte clair sur fonds verts/bruns (toujours avec contour foncé) |

### 4.8 Dégradés clés

```css
--grad-sky:      linear-gradient(180deg, var(--sky-top) 0%, var(--sky-bottom) 100%);
--grad-sun:      radial-gradient(circle at 50% 45%, var(--sun-core) 0%, var(--sun) 55%, var(--sun-deep) 100%);
--grad-lawn:     repeating-linear-gradient(90deg, var(--lawn-light) 0 56px, var(--lawn-dark) 56px 112px);
--grad-fusion:   linear-gradient(120deg, var(--leaf-bright) 0%, var(--sun) 50%, var(--gold-fusion) 100%);
--grad-night:    linear-gradient(180deg, var(--night-top) 0%, var(--night-bottom) 100%);
```

> `--grad-fusion` est **le dégradé identitaire du site** : à réserver aux moments « waouh » (titre hero, séparateurs de fusion, badge de complétion).

### 4.9 Règle d'or chromatique

**60 / 30 / 10** : 60 % de fonds clairs (parchemin/crème/ciel), 30 % de verts pelouse (structure, navigation), 10 % d'or de fusion (actions et points chauds). Le rouge zombie reste < 5 %, réservé au sémantique.

---

## 5. Typographie

### 5.1 Familles

Les polices « vraies » du logo PvZ (**Burbank Big Condensed Bold** + **House of Terror**, House Industries) sont **commerciales**. On utilise des **équivalents web gratuits** (Google Fonts) qui restituent l'esprit, plus une mono lisible pour le code.

| Rôle | Police (par défaut) | Fallback | Esprit |
|---|---|---|---|
| **Display / Hero** | `Luckiest Guy` | `"Bowlby One SC", cursive` | Cartoon brossé, gros titres « PvZ » |
| **Titres de section** | `Fredoka` (600–700) | `"Baloo 2", sans-serif` | Arrondi, joyeux, lisible |
| **Corps de texte** | `Nunito` (400–700) | `system-ui, sans-serif` | Arrondi, très lisible, doux |
| **Code / mono** | `JetBrains Mono` | `"Fira Code", monospace` | Lisible pour C#, ligatures off |
| **Accent « almanach »** *(option)* | `Caveat` | `cursive` | Notes manuscrites, citations lore |

> Si une seule famille « titres » doit servir partout pour alléger : garder **Fredoka** (titres + sous-titres) et **Luckiest Guy** uniquement pour le hero.

### 5.2 Échelle typographique (base 16px, ratio ~1.25)

| Token | Taille | Line-height | Usage |
|---|---|---|---|
| `--fs-hero` | 64px (clamp 40→64) | 1.05 | Titre d'accueil |
| `--fs-h1` | 40px | 1.1 | Titre de page |
| `--fs-h2` | 30px | 1.15 | Section |
| `--fs-h3` | 24px | 1.2 | Sous-section |
| `--fs-body-lg` | 19px | 1.6 | Intro / chapô |
| `--fs-body` | 17px | 1.65 | Corps (confort de lecture doc) |
| `--fs-small` | 14px | 1.5 | Légendes, métadonnées |
| `--fs-code` | 15px | 1.6 | Blocs de code |

### 5.3 Traitement des titres (signature PvZ)

Les gros titres reprennent le **lettrage cartoon à contour** :

```css
.title-pvz {
  font-family: "Luckiest Guy", cursive;
  color: var(--cream);
  -webkit-text-stroke: 3px var(--outline);   /* contour épais */
  paint-order: stroke fill;
  text-shadow: 0 4px 0 var(--wood-dark),     /* relief « gravé » */
               0 6px 10px rgba(0,0,0,.35);
  letter-spacing: .5px;
}
```

- Contour foncé **obligatoire** sur tout texte clair posé sur vert/ciel.
- Éviter le contour sur le corps de texte (lisibilité) — réservé aux titres et boutons.

### 5.4 Règles

- Corps de texte : **toujours `--ink` sur fond clair** (jamais de texte clair sur clair).
- Pas plus de **2 familles** visibles simultanément dans un même bloc.
- Code : fond sombre dédié (voir 9.6), jamais de contour, pas de ligatures pour la clarté C#.

---

## 6. Iconographie & symboles

### 6.1 Système d'icônes

Style **« peint cartoon »** cohérent avec les sprites : formes pleines, **contour `--outline` 2–3px**, coins arrondis, une ombre portée douce. Éviter les icônes ligne fines type Material/Feather pures — si on utilise une librairie linéaire, l'épaissir (stroke 2.5–3) et la colorer.

### 6.2 Symboles canoniques (à dessiner / générer en assets — voir §13)

| Symbole | Signification dans le jeu | Usage sur le site |
|---|---|---|
| U+2600 **Soleil** | Monnaie / ressource | Puce de liste, jauge de progression, « coût » d'un tuto (difficulté) |
| yin-yang **Fusion (yin-yang)** | Combiner deux plantes | Séparateur de sections, badge « combine ceci + cela », logo secondaire |
| U+1F331 **Pousse / Seed packet** | Plante / carte plante | Cartes de tutoriel, vignettes de chapitre |
| U+1FAD8 **Golden Bean** | Système de monnaie/upgrade | Marqueur « premium / étape complétée / pro-tip » |
| U+1F9E0 **Cervelle** | Camp zombie / défaite | Encarts « piège à éviter », erreurs |
| U+1FAA7 **Panneau de bois** | Signalétique de menu | En-têtes de section, encadrés d'avertissement |
| U+1F4DC **Almanach** | Fiches d'info | Encarts de référence / glossaire |

### 6.3 Curseurs (option immersive)

Curseur par défaut = **main/gant** stylisée (le *Glove* du jeu). Au survol d'éléments « plantables » (cartes, boutons) : curseur **graine**. À garder discret pour ne pas nuire à l'usage.

---

## 7. Formes, textures & traitements

### 7.1 Formes

- **Coins arrondis généreux.** Rayons : `--radius-sm 8px`, `--radius-md 16px`, `--radius-lg 24px`, `--radius-pill 999px`.
- **Contour épais** sur les éléments interactifs et cartes : `2–3px solid var(--outline)`.
- **Relief « collant »** : ombre portée dure décalée vers le bas (effet sticker/bouton physique), pas de blur excessif.

### 7.2 Ombres (tokens)

```css
--shadow-sticker: 0 4px 0 var(--outline);                 /* bord dur cartoon */
--shadow-card:    0 6px 0 rgba(43,33,23,.35), 0 10px 18px rgba(0,0,0,.18);
--shadow-pop:     0 8px 0 var(--sun-deep), 0 14px 22px rgba(0,0,0,.22); /* boutons or */
--glow-fusion:    0 0 0 4px var(--sun-glow), 0 0 24px 4px rgba(253,184,39,.6);
```

### 7.3 Textures (assets à générer, cf. §13)

- **Damier de pelouse** (tileable) pour bandeaux/footers.
- **Parchemin** subtil (grain papier) pour les fonds de contenu — opacité faible, ne pas gêner la lecture.
- **Veinage de bois** pour cadres et panneaux.
- **Grain/halo** doré léger pour les zones de fusion.

> Toutes les textures restent **basse intensité** : le site est avant tout de la **documentation**, la lisibilité prime sur le décor.

---

## 8. Mise en page & grille

### 8.1 Structure générale

```
┌───────────────────────────────────────────────┐
│  CIEL (hero) — dégradé --grad-sky + soleil      │  ← bandeau d'accueil
├───────────────────────────────────────────────┤
│  Bandeau PELOUSE (damier) fin                   │  ← séparateur « sol »
├──────────┬────────────────────────────────────┤
│ SIDEBAR  │  CONTENU (parchemin/crème)           │
│ (sommaire│  - titres panneau-bois               │
│  des     │  - prose lisible --ink               │
│  tutos)  │  - blocs de code sombres             │
│          │  - encarts almanach / panneaux       │
├──────────┴────────────────────────────────────┤
│  FOOTER — pelouse + maison/zombie en silhouette │
└───────────────────────────────────────────────┘
```

### 8.2 Grille & espacements

- **Largeur de lecture max :** 720–760px pour la prose (confort doc). Site full-width avec contenu centré.
- **Échelle d'espacement (base 4px) :** `4 · 8 · 12 · 16 · 24 · 32 · 48 · 64 · 96`.
  Tokens : `--space-1`…`--space-9`.
- **Gouttières :** 24–32px. **Rythme vertical :** 24px entre blocs, 48–64px entre sections.
- **Breakpoints :** `sm 480` · `md 768` · `lg 1024` · `xl 1280`. Sidebar repliée < `lg`.

### 8.3 Le motif « pelouse » comme structure

- Les **bandes de damier** servent de séparateurs horizontaux (`--grad-lawn`, hauteur 32–48px) pour marquer « on passe sur la pelouse ».
- Les **rangées de la pelouse** (le jeu a 5–6 lignes) peuvent inspirer une grille de cartes de tutoriels (rangées régulières façon « lawn »).

---

## 9. Composants UI (specs prêtes à coder)

> Tous les composants partagent : contour `--outline`, coins arrondis, ombre « sticker », et un **micro-rebond** au survol (cf. §11).

### 9.1 Bouton primaire — « Seed Packet Button » (action / CTA)

- Fond `--grad-sun`, texte `--paper-white` avec contour, ombre `--shadow-pop`.
- Hover : translateY(-2px) + `--glow-fusion` léger. Active : translateY(2px), ombre réduite (effet appui).
- Forme : `--radius-md`, padding `12px 24px`, `font-family: Fredoka; font-weight:700`.

### 9.2 Bouton secondaire — « Leaf Button »

- Fond `--leaf`, contour `--leaf-deep`, texte crème. Sinon mêmes règles que 9.1 mais ombre `--shadow-sticker`.

### 9.3 Carte de tutoriel — « Seed Packet Card »

- Cadre type sachet de graines : bordure bois (`--wood` 4px) sur fond `--cream`.
- Haut : vignette/illustration (plante ou icône de chapitre).
- Bas : **bandeau de coût** rappelant le coût en soleil → ici, **niveau de difficulté** (ex. U+2600U+2600U+2600 = avancé) + durée estimée.
- Badge d'état en coin : **Argent** (à faire) / **Or `--gold-fusion`** (complété) — réutilise la grammaire Argent→Or.
- Hover : léger tilt + `--glow-fusion`.

### 9.4 Navigation / sommaire

- **Navbar** posée sur un **panneau de bois** (`--wood`, texture veinage), liens en crème à contour.
- Lien actif : surligné `--sun`, petit **soleil** en puce.
- **Sidebar sommaire** : liste des tutoriels en mini seed-packets verticaux ; l'étape courante « pousse » (petit U+1F331) ; étapes faites en doré.

### 9.5 Encarts / callouts (panneaux de bois & almanach)

| Type | Style | Icône |
|---|---|---|
| **Info / Note** | Panneau parchemin `--parchment-deep`, liseré bois | U+1F4DC |
| **Astuce / Pro-tip** | Liseré or `--gold-fusion`, fond `--sun-glow` à 20% | U+1FAD8 |
| **Avertissement** | Liseré `--sun-deep`, fond crème | U+1FAA7 |
| **Danger / Erreur** | Liseré `--danger`, fond rosé léger | U+1F9E0 |

Chaque callout : contour, coin arrondi, icône à gauche dans une pastille ronde contourée.

### 9.6 Blocs de code (crucial — c'est un site de modding C#)

- Fond **sombre dédié** : `#241B12` (brun très foncé, cohérent avec le bois/encre) — *pas* de noir pur.
- Cadre : contour `--wood-dark`, coin `--radius-md`, petite **barre de titre** bois avec le nom de fichier (`Plugin.cs`) et un bouton « copier » en sun.
- Coloration syntaxique chaude et lisible (mots-clés en `--sun`, chaînes en `--leaf-bright`, commentaires en `--ink-soft` clair, types en `--brain` clair). Maintenir un **contraste AA** sur le fond sombre.
- Police `JetBrains Mono`, `--fs-code`, pas de ligatures.

### 9.7 Hero d'accueil

- Fond `--grad-sky`, **soleil** `--grad-sun` en haut à droite (légèrement animé, cf. §11), silhouette de pelouse en bas.
- Titre en `.title-pvz` (Luckiest Guy), accroche en Fredoka, **2 boutons** (Commencer = seed packet button ; Voir les tutos = leaf button).
- Mascotte (plante hybride, cf. §13) en illustration d'accroche, côté droit.

### 9.8 Badge de difficulté / progression « Argent → Or »

- Jauge ou pastille reprenant la montée **Argent (#C7CDD4) → Or (`--gold-fusion`)**.
- Étapes de tuto : verrouillé = grisé argent ; en cours = vert qui « pousse » ; complété = or + yin-yang.

### 9.9 Footer

- Bandeau **pelouse** (damier) + silhouette maison de banlieue / zombie qui pointe.
- Liens utiles, crédits, mention « Fan project — non affilié à PopCap/EA ».

---

## 10. Voix & ton (éditorial)

Le site est en **anglais** ; ces principes guident la rédaction et les micro-textes.

- **Clair d'abord, fun ensuite.** C'est de la doc technique : les étapes doivent être limpides. L'humour PvZ assaisonne, il ne remplace jamais l'info.
- **Encourageant, complice.** Parler au lecteur comme à un apprenti modder (« You'll build your first mod in minutes »).
- **Vocabulaire métier assumé** (BepInEx, DLL, CustomizeLib, `Awake()`) mais **toujours expliqué** la première fois.
- **Clins d'œil PvZ dosés :** un tuto = une « plante à faire pousser » ; une étape réussie = « sunny side up » ; un piège = « don't let the zombies eat your brains ». À utiliser dans les titres et empty states, pas dans les instructions critiques.
- **Microcopy types :**
  - Bouton démarrage : *« Plant your first mod »*
  - État vide : *« No mods here yet — let's grow one. »*
  - Étape complétée : *« Fused! On to the next one. »*
  - Erreur : *« Uh-oh, a zombie got in. Check the steps above. »*

> Astuce : conserver un **glossaire** (encart almanach) pour les termes techniques.

---

## 11. Animations & micro-interactions

Esprit : **vivant et rebondissant**, jamais clinquant. Tout respecte `prefers-reduced-motion`.

| Élément | Animation | Détail |
|---|---|---|
| Soleil (hero) | Pulsation lente + légère rotation | 6–8s, `ease-in-out`, amplitude faible |
| Cartes/boutons | Micro-rebond au survol | `transform: translateY(-2px) scale(1.02)`, `cubic-bezier(.34,1.56,.64,1)` (overshoot) |
| Boutons (clic) | Enfoncement | translateY(+2px), ombre réduite |
| Plantes/mascotte | « Idle bobbing » | oscillation verticale ±4px, 2.5s, infinie |
| Transition de fusion | Glow doré + yin-yang qui tourne | sur séparateurs et passage avant/après |
| Apparition au scroll | Fade + slide-up léger | 16px, 400ms, en cascade douce |
| Lien actif | Soleil qui « lève » | petite translation/scale de la puce |

```css
--ease-bounce: cubic-bezier(.34, 1.56, .64, 1);
--dur-fast: 150ms; --dur-base: 250ms; --dur-slow: 450ms;

@media (prefers-reduced-motion: reduce) {
  *, *::before, *::after { animation: none !important; transition: none !important; }
}
```

---

## 12. Accessibilité (non négociable)

- **Contraste texte ≥ 4.5:1** (corps) / **≥ 3:1** (gros titres). Vérifié pour les paires clés :
  - `--ink #3A2A1A` sur `--parchment #F4E7C8` → ≈ **11.3:1** ✓
  - `--ink` sur `--cream #FFF8E7` → ≈ **13.0:1** ✓
  - `--ink` sur `--gold-fusion`/`--sun` (texte foncé sur bouton or) → ≈ **7.9:1** ✓
  - `--paper-white` sur `--leaf #4A8B2C` → ≈ **4.2:1** : OK pour gros texte/boutons ; pour de longs paragraphes, préférer `--ink` sur fond clair
  - Texte clair sur vert/ciel : **toujours** accompagné du **contour `--outline`** (le contour assure la séparation ; ne pas se reposer dessus seul pour des longs paragraphes — réserver aux titres/boutons).
  - Code : vérifier chaque couleur de syntaxe sur `#241B12` (viser ≥ 4.5:1 ; éclaircir les teintes si besoin).
- **Cibles tactiles ≥ 44×44px.**
- **Focus visible** : anneau `--glow-fusion` ou outline 3px `--sun-deep`, jamais supprimé.
- **Ne pas coder l'information par la couleur seule** : la progression Argent/Or doit aussi porter une **icône/texte** (yin-yang, « Done »).
- **Images décoratives** `alt=""` ; illustrations porteuses de sens = `alt` descriptif.
- **Respect de `prefers-reduced-motion`** (cf. §11) et `prefers-color-scheme` (cf. mode nuit §4.6 pour une éventuelle variante sombre).

---

## 13. Assets à générer (avec prompts)

Liste des assets graphiques à produire ensuite (génération IA et/ou vectorisation). Prompts en **anglais** (meilleurs résultats). Style commun à injecter :

> **Style commun :** *Plants vs. Zombies cartoon style, hand-painted gouache look, thick dark outlines, bold saturated colors, soft drop shadow, playful, sunny suburban lawn-defense aesthetic, game asset on transparent background.*

| # | Asset | Prompt (à compléter du style commun) | Format |
|---|---|---|---|
| 1 | **Logo / wordmark du site** | `Bold cartoon game logo wordmark, the words [SITE NAME], chunky condensed letters with thick black outline and cream fill, a small glowing yin-yang fusion symbol and a sun integrated` | SVG + PNG |
| 2 | **Mascotte — plante hybride** | `A friendly fused hybrid plant mascot, half peashooter half sunflower, glowing golden fusion aura, big expressive cartoon eyes, waving` | PNG transparent |
| 3 | **Soleil collectible** | `Glowing cartoon sun token, golden radial gradient, smiling subtle face optional, thick outline` | SVG/PNG |
| 4 | **Symbole Fusion yin-yang** | `Stylized yin-yang made of a green leaf and a golden sun half, glowing seam, game icon` | SVG |
| 5 | **Cadre seed packet** (UI) | `Empty seed packet frame, wooden tan border, paper label inside, sun-cost banner at the bottom, front-facing game UI` | SVG/PNG 9-slice |
| 6 | **Panneau de bois** (en-têtes/encarts) | `Hand-painted wooden sign board, two posts, rope, blank center, cartoon game UI` | PNG 9-slice |
| 7 | **Texture pelouse (tileable)** | `Seamless tileable cartoon lawn grid, alternating light and dark green stripes, top-down, hand-painted` | PNG tileable |
| 8 | **Texture parchemin** | `Subtle seamless aged parchment paper texture, warm cream, faint grain` | PNG tileable |
| 9 | **Texture bois** | `Seamless wood grain texture, warm brown, hand-painted cartoon` | PNG tileable |
| 10 | **Hero — pelouse de banlieue** | `Sunny suburban backyard lawn defense scene, bright blue sky, picket house, daytime, wide banner composition, empty foreground for text` | PNG large |
| 11 | **Silhouette footer** (maison + zombie) | `Cartoon suburban house silhouette with a zombie peeking, lawn foreground, banner` | PNG |
| 12 | **Jeu d'icônes** (soleil, graine, cervelle, golden bean, almanach, gant) | `Set of cartoon game UI icons: sun, seed sprout, brain, golden bean coin, almanac book, gardening glove, consistent thick-outline style` | SVG set |
| 13 | **Badges Argent / Or** | `Two state badges, one silver locked, one golden completed with a small yin-yang, cartoon outline` | SVG |
| 14 | **Favicon** | `Simple bold favicon: a sun fused with a green leaf, thick outline, 64x64` | SVG/PNG/ICO |

> **Note légale assets :** projet fan-made. Générer des assets **originaux inspirés** de la DA, ne pas réutiliser de sprites officiels PopCap/EA. Prévoir la mention « non affilié » dans le footer.

---

## 14. Design tokens récapitulatifs (copier-coller)

### 14.1 CSS `:root`

```css
:root {
  /* — Pelouse (primaires) — */
  --lawn-light:#A7D94A; --lawn-dark:#8DC63F;
  --leaf:#4A8B2C; --leaf-deep:#356B1E; --leaf-bright:#7ED957;

  /* — Fusion / soleil (signature) — */
  --sun:#FDB827; --sun-core:#FFC81F; --sun-deep:#F59E1B;
  --sun-glow:#FFE89A; --gold-fusion:#E8A317;

  /* — Ciel & fonds — */
  --sky-top:#7FCBEE; --sky-bottom:#CFEFFB;
  --parchment:#F4E7C8; --parchment-deep:#EAD7A8; --cream:#FFF8E7;

  /* — Bois & matières — */
  --wood:#6E4A2A; --wood-dark:#5A3C22; --wood-tan:#C9A06B;

  /* — Zombies / sémantique — */
  --zombie-skin:#9AA98C; --zombie-cloth:#6B5436; --brain:#D98AA8;
  --danger:#D7352B; --danger-deep:#A8241C;

  /* — Nuit / brouillard — */
  --night-top:#2A2F55; --night-bottom:#1E2240; --fog:#B9C4C9;

  /* — Neutres / texte — */
  --ink:#3A2A1A; --ink-soft:#6B5A45; --outline:#2B2117; --paper-white:#FFFFFF;
  --silver:#C7CDD4;

  /* — Dégradés — */
  --grad-sky:linear-gradient(180deg,var(--sky-top),var(--sky-bottom));
  --grad-sun:radial-gradient(circle at 50% 45%,var(--sun-core),var(--sun) 55%,var(--sun-deep));
  --grad-lawn:repeating-linear-gradient(90deg,var(--lawn-light) 0 56px,var(--lawn-dark) 56px 112px);
  --grad-fusion:linear-gradient(120deg,var(--leaf-bright),var(--sun) 50%,var(--gold-fusion));
  --grad-night:linear-gradient(180deg,var(--night-top),var(--night-bottom));

  /* — Rayons — */
  --radius-sm:8px; --radius-md:16px; --radius-lg:24px; --radius-pill:999px;

  /* — Ombres / glow — */
  --shadow-sticker:0 4px 0 var(--outline);
  --shadow-card:0 6px 0 rgba(43,33,23,.35),0 10px 18px rgba(0,0,0,.18);
  --shadow-pop:0 8px 0 var(--sun-deep),0 14px 22px rgba(0,0,0,.22);
  --glow-fusion:0 0 0 4px var(--sun-glow),0 0 24px 4px rgba(253,184,39,.6);

  /* — Espacements (base 4px) — */
  --space-1:4px; --space-2:8px; --space-3:12px; --space-4:16px;
  --space-5:24px; --space-6:32px; --space-7:48px; --space-8:64px; --space-9:96px;

  /* — Typo — */
  --font-display:"Luckiest Guy",cursive;
  --font-head:"Fredoka",sans-serif;
  --font-body:"Nunito",system-ui,sans-serif;
  --font-mono:"JetBrains Mono","Fira Code",monospace;
  --fs-hero:clamp(40px,6vw,64px); --fs-h1:40px; --fs-h2:30px; --fs-h3:24px;
  --fs-body-lg:19px; --fs-body:17px; --fs-small:14px; --fs-code:15px;

  /* — Mouvement — */
  --ease-bounce:cubic-bezier(.34,1.56,.64,1);
  --dur-fast:150ms; --dur-base:250ms; --dur-slow:450ms;

  /* — Layout — */
  --content-max:760px; --gutter:24px;
  --bp-sm:480px; --bp-md:768px; --bp-lg:1024px; --bp-xl:1280px;
}
```

### 14.2 JSON (pour outils / design tokens)

```json
{
  "color": {
    "lawn": { "light":"#A7D94A","dark":"#8DC63F" },
    "leaf": { "base":"#4A8B2C","deep":"#356B1E","bright":"#7ED957" },
    "fusion": { "sun":"#FDB827","sunCore":"#FFC81F","sunDeep":"#F59E1B","sunGlow":"#FFE89A","gold":"#E8A317" },
    "sky": { "top":"#7FCBEE","bottom":"#CFEFFB" },
    "surface": { "parchment":"#F4E7C8","parchmentDeep":"#EAD7A8","cream":"#FFF8E7" },
    "wood": { "base":"#6E4A2A","dark":"#5A3C22","tan":"#C9A06B" },
    "zombie": { "skin":"#9AA98C","cloth":"#6B5436","brain":"#D98AA8" },
    "semantic": { "danger":"#D7352B","dangerDeep":"#A8241C" },
    "night": { "top":"#2A2F55","bottom":"#1E2240","fog":"#B9C4C9" },
    "text": { "ink":"#3A2A1A","inkSoft":"#6B5A45","outline":"#2B2117","onDark":"#FFFFFF","silver":"#C7CDD4" }
  },
  "radius": { "sm":8,"md":16,"lg":24,"pill":999 },
  "space": { "1":4,"2":8,"3":12,"4":16,"5":24,"6":32,"7":48,"8":64,"9":96 },
  "font": {
    "display":"Luckiest Guy","head":"Fredoka","body":"Nunito","mono":"JetBrains Mono",
    "size": { "hero":64,"h1":40,"h2":30,"h3":24,"bodyLg":19,"body":17,"small":14,"code":15 }
  },
  "motion": { "easeBounce":"cubic-bezier(.34,1.56,.64,1)","fast":150,"base":250,"slow":450 }
}
```

### 14.3 Import des polices

```html
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link href="https://fonts.googleapis.com/css2?family=Luckiest+Guy&family=Fredoka:wght@400;500;600;700&family=Nunito:wght@400;600;700;800&family=JetBrains+Mono:wght@400;500;700&display=swap" rel="stylesheet">
```

---

## 15. Do / Don't

**À faire OK**

- Garder le **contenu lisible** : parchemin/crème + `--ink`, prose en colonne ≤ 760px.
- Réserver l'**or de fusion** aux actions et aux moments forts (loi 60/30/10).
- Mettre des **contours épais** et des **ombres « sticker »** sur l'interactif.
- Exploiter le **fil rouge Fusion** (yin-yang, avant/après, Argent→Or) de façon cohérente.
- Soigner les **blocs de code** : c'est le cœur fonctionnel d'un site de modding.

**À éviter NON**

- Flat design froid, gradients SaaS bleus, UI corporate.
- Texte clair sur fond clair, ou texte de paragraphe clair sur vert sans contraste suffisant.
- Surcharger de textures au point de gêner la lecture des tutoriels.
- Multiplier les polices (max 2 visibles par bloc, +1 pour le code).
- Réutiliser des **sprites officiels** PopCap/EA (assets originaux uniquement).
- Animations tape-à-l'œil ignorant `prefers-reduced-motion`.

---

## Annexe — Sources de recherche

- PvZ: Fusion Wiki (mécaniques, fusions, Golden Bean, Zen Garden, difficultés) — https://pvzfusion.wiki.gg/wiki/Mechanics · https://pvz-fusion.fandom.com/wiki/PvZ:_Fusion_Wiki
- Guide fusions & présentation du jeu (LanPiaoPiao / Green Fly, mécanique de fusion) — https://pvzfusiondownload.com/plant-fusion-combinations-guide/
- Plants vs. Zombies — Style guides officiels (PvZ2 / Garden Warfare / PvZ3) — https://plantsvszombies.fandom.com/wiki/Style_guide
- Typographie du logo PvZ (Burbank Big Condensed Bold, House of Terror) — https://fontmeme.com/plants-vs-zombies-font/
- UI/UX de Plants vs. Zombies (seed packets, soleil, grille de pelouse) — https://medium.com/@writer_angel/breaking-down-the-ui-ux-elements-that-make-plants-vs-zombies-addictive-2959ce85163f

*Fan project — non affilié à PopCap Games ou Electronic Arts. Plants vs. Zombies™ appartient à ses ayants droit.*
