import { VideoProvider } from '../../../models/tutorial/tutorial.model';

export interface ParsedVideo {
  provider: VideoProvider;
  videoId: string;
}

const YOUTUBE_ID = /^[A-Za-z0-9_-]{11}$/;
const VIMEO_ID = /^\d+$/;

/**
 * Extrait provider + identifiant canonique d'une URL vidéo, côté client.
 * Whitelist stricte d'hôtes et validation du format de l'id : aucune entrée
 * arbitraire ne peut donc produire une URL d'embed inattendue.
 * Retourne `null` si l'URL n'est pas reconnue (le rendu retombe alors sur un lien sûr).
 */
export function parseVideoUrl(raw: string | null | undefined): ParsedVideo | null {
  if (!raw) return null;

  let url: URL;
  try {
    url = new URL(raw.trim());
  } catch {
    return null;
  }

  if (url.protocol !== 'https:' && url.protocol !== 'http:') return null;

  const host = url.hostname.replace(/^www\./, '').toLowerCase();

  // YouTube : youtu.be/<id>, youtube.com/watch?v=<id>, /embed/<id>, /shorts/<id>
  if (host === 'youtu.be') {
    return youtube(url.pathname.slice(1));
  }
  if (host === 'youtube.com' || host === 'youtube-nocookie.com' || host === 'm.youtube.com') {
    const v = url.searchParams.get('v');
    if (v) return youtube(v);
    const segments = url.pathname.split('/').filter(Boolean);
    if ((segments[0] === 'embed' || segments[0] === 'shorts' || segments[0] === 'v') && segments[1]) {
      return youtube(segments[1]);
    }
    return null;
  }

  // Vimeo : vimeo.com/<id>, player.vimeo.com/video/<id>
  if (host === 'vimeo.com' || host === 'player.vimeo.com') {
    const segments = url.pathname.split('/').filter(Boolean);
    const id = segments[segments.length - 1];
    return vimeo(id);
  }

  return null;
}

function youtube(id: string): ParsedVideo | null {
  return YOUTUBE_ID.test(id) ? { provider: 'youtube', videoId: id } : null;
}

function vimeo(id: string): ParsedVideo | null {
  return VIMEO_ID.test(id) ? { provider: 'vimeo', videoId: id } : null;
}

/** Construit l'URL d'embed canonique (no-cookie YouTube / player Vimeo). */
export function buildEmbedUrl(provider: VideoProvider, videoId: string): string | null {
  switch (provider) {
    case 'youtube':
      return YOUTUBE_ID.test(videoId)
        ? `https://www.youtube-nocookie.com/embed/${videoId}`
        : null;
    case 'vimeo':
      return VIMEO_ID.test(videoId) ? `https://player.vimeo.com/video/${videoId}` : null;
    default:
      return null;
  }
}
