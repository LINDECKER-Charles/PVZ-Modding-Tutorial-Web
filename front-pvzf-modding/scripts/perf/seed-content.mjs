/**
 * Jeu de contenu réaliste pour la mesure de performance (Lighthouse), créé par l'API
 * publique d'une pile locale jetable : modules et mini-cours riches (code, images,
 * galerie, comparaison, encadrés), sujets de forum avec extraits de code, un sujet
 * très commenté (réponses imbriquées, réactions) et des avatars.
 *
 * Usage (pile Docker de mesure, cf. docs/qualite/performance.md) :
 *   node scripts/perf/seed-content.mjs --base http://localhost:8260 \
 *     --email e2e@local.test --password 'E2e!Local-Passw0rd' [--commenters c1@local.test,c2@local.test]
 *
 * Pré-requis : le compte `--email` a le rôle MODDER ou plus, les comptes `--commenters`
 * existent et sont vérifiés (promotion et vérification se font en SQL sur la base
 * jetable, l'API n'exposant volontairement aucun raccourci). Le script n'est PAS
 * idempotent : il vise une base vierge et écrit sur stdout les URL à mesurer (JSON).
 */
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import sharp from 'sharp';

const FRONT_ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
const SPRITES = path.join(FRONT_ROOT, 'public', 'assets', 'pvzf');

const args = Object.fromEntries(
  process.argv
    .slice(2)
    .reduce((pairs, token, i, all) => (token.startsWith('--') ? [...pairs, [token.slice(2), all[i + 1]]] : pairs), []),
);
const BASE = (args.base ?? 'http://localhost:8260').replace(/\/$/, '');
const EMAIL = args.email ?? 'e2e@local.test';
const PASSWORD = args.password ?? 'E2e!Local-Passw0rd';
const COMMENTERS = (args.commenters ?? '').split(',').filter(Boolean);
const COMMENTER_PASSWORD = args['commenter-password'] ?? PASSWORD;

/** Session HTTP minimale : cookies d'auth (HttpOnly) rejoués à la main. */
class Session {
  #cookies = new Map();

  async request(method, url, body, { form = false } = {}) {
    const headers = { Accept: 'application/json' };
    if (this.#cookies.size) {
      headers.Cookie = [...this.#cookies].map(([k, v]) => `${k}=${v}`).join('; ');
    }
    let payload;
    if (form) {
      payload = body;
    } else if (body !== undefined) {
      headers['Content-Type'] = 'application/json';
      payload = JSON.stringify(body);
    }
    const res = await fetch(`${BASE}${url}`, { method, headers, body: payload });
    for (const cookie of res.headers.getSetCookie()) {
      const [pair] = cookie.split(';');
      const eq = pair.indexOf('=');
      this.#cookies.set(pair.slice(0, eq).trim(), pair.slice(eq + 1).trim());
    }
    const text = await res.text();
    if (!res.ok) throw new Error(`${method} ${url} -> ${res.status} ${text.slice(0, 300)}`);
    const json = text ? JSON.parse(text) : null;
    // Certaines actions renvoient le ServiceResult complet ({ success, data }).
    return json && typeof json === 'object' && 'data' in json ? json.data : json;
  }

  login(email, password) {
    return this.request('POST', '/api/auth/login', { email, password });
  }
}

const fileForm = (buffer, name, type) => {
  const form = new FormData();
  form.append('file', new Blob([buffer], { type }), name);
  return form;
};

/**
 * Capture d'écran synthétique (1600x900) : fond bruité + sprites composés. Le bruit
 * rapproche le poids des PNG/WebP de vraies captures de jeu (sinon un aplat pèse 2 Ko).
 */
async function screenshot(seed, sprites) {
  const width = 1600;
  const height = 900;
  const noise = Buffer.alloc(width * height * 3);
  let x = seed * 9301 + 49297;
  for (let i = 0; i < noise.length; i++) {
    x = (x * 1103515245 + 12345) & 0x7fffffff;
    const base = i % 3 === 1 ? 140 : i % 3 === 2 ? 90 : 70;
    noise[i] = Math.min(255, base + ((x >> 16) % 60));
  }
  const layers = await Promise.all(
    sprites.map(async (name, i) => ({
      input: await sharp(path.join(SPRITES, `${name}.png`)).resize(360).png().toBuffer(),
      left: 80 + i * 420,
      top: 200 + (i % 2) * 120,
    })),
  );
  return sharp(noise, { raw: { width, height, channels: 3 } }).composite(layers).png().toBuffer();
}

const CSHARP = `using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(FusionMod.SunflowerBoost), "Sunflower Boost", "1.2.0", "pvzf-modding")]
[assembly: MelonGame("LanPiaoPiao", "PlantsVsZombiesRH")]

namespace FusionMod
{
    public sealed class SunflowerBoost : MelonMod
    {
        private static MelonPreferences_Entry<int> _sunPerTick;

        public override void OnInitializeMelon()
        {
            var category = MelonPreferences.CreateCategory("SunflowerBoost");
            _sunPerTick = category.CreateEntry("SunPerTick", 50, "Soleil produit par cycle");
            LoggerInstance.Msg($"Sunflower Boost charge : {_sunPerTick.Value} soleils par cycle.");
        }

        [HarmonyPatch(typeof(Plant), nameof(Plant.ProduceSun))]
        private static class ProduceSunPatch
        {
            private static bool Prefix(Plant __instance)
            {
                if (__instance.thePlantType != PlantType.SunFlower)
                    return true;

                var position = __instance.transform.position;
                CreateItem.Instance.SetCoin(0, 0, (int)CoinType.Sun, _sunPerTick.Value, position);
                return false;
            }
        }
    }
}`;

const JSON_CONFIG = `{
  "id": "sunflower_boost",
  "displayName": { "en": "Sunflower Boost", "fr": "Tournesol dope" },
  "plant": {
    "type": "SunFlower",
    "cost": 50,
    "cooldown": 7.5,
    "health": 300,
    "sunPerCycle": 50
  },
  "fusion": [
    { "with": "TwinSunflower", "result": "SunShroom", "sun": 125 },
    { "with": "Marigold", "result": "GoldenBloom", "sun": 200 }
  ]
}`;

const BASH = `# Compiler puis déployer le mod dans le dossier du jeu
dotnet build -c Release FusionMod.csproj
cp bin/Release/net6.0/FusionMod.dll "$PVZF_DIR/Mods/"
tail -f "$PVZF_DIR/MelonLoader/Latest.log"`;

const md = (title, paragraphs = 3) =>
  `## ${title}\n\n` +
  Array.from(
    { length: paragraphs },
    (_, i) =>
      `Le patch **Harmony** intercepte \`Plant.ProduceSun\` avant l'exécution du code d'origine. ` +
      `Retourner \`false\` dans le *prefix* court-circuite la méthode : c'est ce qui permet de remplacer ` +
      `la quantité de soleil produite sans toucher à l'assembly du jeu (étape ${i + 1}). ` +
      `Pensez à vérifier le journal MelonLoader après chaque modification, et à tester en partie rapide ` +
      `avant de publier votre mod.`,
  ).join('\n\n') +
  `\n\nDocumentation : [Harmony](https://harmony.pardeike.net/articles/intro.html), sources sur https://github.com/pardeike/Harmony.` +
  `\n\n- Installer MelonLoader 0.6\n- Référencer \`Assembly-CSharp.dll\`\n- Activer le mode développeur\n\n` +
  `| Paramètre | Valeur | Effet |\n|---|---|---|\n| SunPerTick | 50 | soleils par cycle |\n| Cooldown | 7,5 s | recharge |\n`;

async function main() {
  const author = new Session();
  await author.login(EMAIL, PASSWORD);

  // --- Avatars ---
  const avatarSprites = ['mascotte-idle', 'mascotte-thinking', 'mascotte-protips', 'goodzombies'];
  const commenters = [];
  for (const [i, email] of COMMENTERS.entries()) {
    const session = new Session();
    await session.login(email, COMMENTER_PASSWORD);
    commenters.push(session);
    const png = await readFile(path.join(SPRITES, `${avatarSprites[(i + 1) % avatarSprites.length]}.png`));
    await session.request('PATCH', '/api/user/pdp', fileForm(png, 'avatar.png', 'image/png'), { form: true });
  }
  const authorAvatar = await readFile(path.join(SPRITES, 'mascotte-idle.png'));
  await author.request('PATCH', '/api/user/pdp', fileForm(authorAvatar, 'avatar.png', 'image/png'), { form: true });

  // --- Médias de leçon (dérivés WebP générés par l'API) ---
  const shots = [
    ['plant', 'panneau-1'],
    ['cardre', 'gold-badge'],
    ['parchemin', 'golden-bean'],
    ['silver-lock', 'bubble'],
    ['ruban', 'panneau-2'],
    ['mascotte-warning', 'fusion-logo'],
  ];
  const media = [];
  for (const [i, sprites] of shots.entries()) {
    const buffer = await screenshot(i + 1, sprites.filter(Boolean));
    media.push(
      await author.request('POST', '/api/tutorial/media', fileForm(buffer, `capture-${i + 1}.png`, 'image/png'), {
        form: true,
      }),
    );
  }
  const image = (m, alt, caption) => ({ url: m.url, srcset: m.srcset, width: m.width, height: m.height, alt, caption });

  // --- Modules et mini-cours ---
  const moduleTitles = [
    'Bien démarrer avec MelonLoader',
    'Créer sa première plante',
    'Fusions et recettes personnalisées',
    'Interface et menus en jeu',
    'Équilibrage et tests',
    'Publier et maintenir un mod',
  ];
  let richLesson = null;
  let richModule = null;
  for (const [m, title] of moduleTitles.entries()) {
    const moduleSlug = await author.request('POST', '/api/tutorial/modules', {
      title,
      summary: `Module ${m + 1} : ${title.toLowerCase()}, de l'installation des outils au premier patch Harmony testé en jeu.`,
      language: 'en',
      publish: true,
    });
    // Les créations renvoient le slug seul : l'identifiant se relit sur le détail.
    const { id: moduleId } = await author.request('GET', `/api/tutorial/modules/${moduleSlug}`);
    for (let l = 0; l < 5; l++) {
      const rich = m === 1 && l === 0;
      const blocks = rich
        ? [
            { type: 'markdown', markdown: md('Objectif du mini-cours', 2) },
            { type: 'callout', calloutVariant: 'objectives', heading: 'Objectifs', markdown: '- Comprendre les patchs Harmony\n- Lire le journal MelonLoader\n- Publier une première plante' },
            { type: 'code', language: 'csharp', fileName: 'SunflowerBoost.cs', code: CSHARP },
            { type: 'image', images: [image(media[0], 'Tournesol modifié en partie rapide', 'Le tournesol produit 50 soleils par cycle')] },
            { type: 'markdown', markdown: md('Configurer la plante', 3) },
            { type: 'code', language: 'json', fileName: 'plant.json', code: JSON_CONFIG },
            { type: 'callout', calloutVariant: 'tip', heading: 'Astuce', markdown: 'Gardez une sauvegarde du dossier `Mods/` avant chaque essai.' },
            {
              type: 'gallery',
              images: [
                image(media[1], 'Écran de sélection des plantes', 'Sélection'),
                image(media[2], 'Almanach avec la nouvelle plante', 'Almanach'),
                image(media[3], 'Partie en cours au niveau 3', 'Niveau 3'),
                image(media[4], 'Écran de victoire', 'Victoire'),
              ],
            },
            { type: 'callout', calloutVariant: 'warning', heading: 'Attention', markdown: 'Un prefix qui retourne `false` désactive aussi les autres mods qui patchent la même méthode.' },
            {
              type: 'compare',
              compare: {
                beforeUrl: media[5].url,
                afterUrl: media[0].url,
                beforeLabel: 'Avant',
                afterLabel: 'Après',
                beforeAlt: 'Tournesol d’origine',
                afterAlt: 'Tournesol modifié',
              },
            },
            { type: 'markdown', markdown: md('Déployer et vérifier', 2) },
            { type: 'code', language: 'bash', fileName: 'deploy.sh', code: BASH },
            { type: 'callout', calloutVariant: 'recap', heading: 'Récapitulatif', markdown: 'Vous savez patcher une méthode, configurer une plante et vérifier le résultat en jeu.' },
          ]
        : [
            { type: 'markdown', markdown: md(`Étape ${l + 1}`, 2) },
            { type: 'code', language: 'csharp', fileName: 'Patch.cs', code: CSHARP.split('\n').slice(0, 18).join('\n') },
            { type: 'callout', calloutVariant: 'note', heading: 'Note', markdown: 'Relancez le jeu après chaque compilation.' },
          ];
      const lesson = await author.request('POST', `/api/tutorial/modules/${moduleId}/lessons`, {
        title: rich ? 'Patcher la production de soleil avec Harmony' : `${title} — partie ${l + 1}`,
        summary: 'Un mini-cours pas à pas, avec code commenté et captures de chaque étape.',
        publish: true,
        difficulty: 1 + ((m + l) % 3),
        blocks: blocks.map((b, order) => ({ id: 0, order, ...b })),
      });
      if (rich) {
        richLesson = lesson;
        richModule = moduleSlug;
      }
    }
  }

  // --- Forum ---
  const tags = ['harmony', 'melonloader', 'fusion', 'plantes', 'zombies', 'ui', 'debug', 'release'];
  let richTopic = null;
  for (let t = 0; t < 30; t++) {
    const rich = t === 0;
    const topic = await author.request('POST', '/api/topics', {
      title: rich ? 'Mon prefix Harmony désactive les autres mods : comment chaîner proprement ?' : `Question ${t + 1} : ${tags[t % tags.length]} et compatibilité des mods`,
      type: t % 3 === 0 ? 'tutorial' : 'question',
      bodyMarkdown: md('Contexte', rich ? 4 : 2),
      excerpt: 'Retour d’expérience et question sur la compatibilité entre plusieurs mods Harmony.',
      categoryId: 1 + (t % 6),
      tags: [tags[t % tags.length], tags[(t + 3) % tags.length]],
      snippets: rich
        ? [
            { title: 'Patch actuel', fileName: 'ProduceSunPatch.cs', language: 'csharp', code: CSHARP, order: 0 },
            { title: 'Configuration', fileName: 'plant.json', language: 'json', code: JSON_CONFIG, order: 1 },
          ]
        : [],
      publish: true,
      language: 'en',
    });
    if (rich) {
      const slug = typeof topic === 'string' ? topic : topic.slug;
      const { id } = await author.request('GET', `/api/topics/${slug}`);
      richTopic = { id, slug };
    }
  }

  const writers = commenters.length ? commenters : [author];
  const commentBody = (n) =>
    `Réponse ${n} : utilisez un **postfix** plutôt qu'un prefix quand c'est possible.\n\n` +
    '```csharp\n[HarmonyPostfix]\nprivate static void Postfix(Plant __instance) => Boost(__instance);\n```\n\n' +
    'Sinon, `HarmonyPriority(Priority.Low)` laisse passer les autres patchs avant le vôtre.';
  for (let c = 0; c < 27; c++) {
    await writers[c % writers.length].request('POST', `/api/topics/${richTopic.id}/comments`, {
      bodyMarkdown: commentBody(c + 1),
      parentCommentId: null,
    });
  }
  // La création ne renvoie pas d'identifiant : les réponses visent les racines relues.
  const listed = await author.request('GET', `/api/topics/${richTopic.id}/comments?limit=50&offset=0`);
  const roots = (Array.isArray(listed) ? listed : (listed.items ?? [])).map((comment) => comment.id);
  for (let r = 0; r < 9; r++) {
    await writers[(r + 1) % writers.length].request('POST', `/api/topics/${richTopic.id}/comments`, {
      bodyMarkdown: commentBody(28 + r),
      parentCommentId: roots[r % Math.min(roots.length, 4)],
    });
  }
  for (const [i, writer] of writers.entries()) {
    for (const type of ['heart', 'tada', 'rocket'].slice(0, i + 1)) {
      await writer.request('POST', '/api/reactions', { target: 'topic', targetId: richTopic.id, type });
    }
  }

  process.stdout.write(
    `${JSON.stringify(
      {
        home: '/en',
        tutorialHub: '/en/tutorial',
        module: `/en/tutorial/module/${richModule}`,
        lesson: `/en/tutorial/lecon/${richLesson}`,
        forum: '/en/forum',
        topic: `/en/forum/${richTopic.slug}`,
        legal: '/en/mentions-legales',
      },
      null,
      2,
    )}\n`,
  );
}

main().catch((error) => {
  console.error(error);
  process.exit(1);
});
