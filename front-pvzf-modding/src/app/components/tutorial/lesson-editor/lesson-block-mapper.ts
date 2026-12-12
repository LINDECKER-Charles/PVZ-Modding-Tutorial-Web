/**
 * Mapping pur entre les blocs éditables (état interne de l'éditeur de leçon)
 * et les ContentBlock/ContentBlockInput du domaine tutoriel.
 *
 * Module de fonctions sans composant ni DI : tout est testable sans TestBed.
 * Les structures manipulent des FormControl/WritableSignal (création directe,
 * hors contexte d'injection) pour rester compatibles zoneless/OnPush.
 */
import { WritableSignal, signal } from '@angular/core';
import { FormControl, Validators } from '@angular/forms';

import { parseVideoUrl } from '../../shared/video-embed/video-url';
import {
  CompareMedia,
  ContentBlock,
  ContentBlockInput,
  ContentBlockType,
  MediaImage,
} from '../../../models/tutorial/tutorial.model';
import { CalloutVariant, getCalloutVariant } from '../../../models/tutorial/callout-catalog';

// --- Limites de saisie (partagées composant/validation) ----------------------

export const TITLE_MIN = 3;
export const TITLE_MAX = 160;
export const SUMMARY_MAX = 300;
export const MARKDOWN_MAX = 80_000;
export const CODE_MAX = 40_000;
export const VIDEO_TITLE_MAX = 200;
export const HEADING_MAX = 160;
export const CAPTION_MAX = 300;
export const ALT_MAX = 300;
export const LABEL_MAX = 80;
export const GALLERY_MAX = 12;

// --- Types éditables ----------------------------------------------------------

/** Champs responsive optionnels d'une image (issus de l'upload Sharp). */
export interface ImageVariants {
  srcset?: string;
  width?: number;
  height?: number;
}

/** Ligne d'image éditable (bloc image/gallery) : url + caption + alt + variantes Sharp. */
export interface EditableImage {
  uid: number;
  url: FormControl<string>;
  caption: FormControl<string>;
  alt: FormControl<string>;
  /** Upload en cours pour cette ligne. */
  uploading: WritableSignal<boolean>;
  /** Progression de l'upload en cours (0..100). */
  progress: WritableSignal<number>;
  /** Variantes responsive (srcset/width/height) capturées à l'upload, non éditables. */
  variants: WritableSignal<ImageVariants>;
}

/** Bloc éditable (état interne) : un FormControl par champ saisissable. */
export interface EditableBlock {
  /** Identité locale stable pour le tracking @for + DnD. */
  uid: number;
  /** id back si bloc existant (réutilisé en mise à jour). */
  id?: number;
  type: ContentBlockType;
  // markdown
  markdown: FormControl<string>;
  // code
  code: FormControl<string>;
  language: FormControl<string>;
  fileName: FormControl<string>;
  // video
  videoUrl: FormControl<string>;
  videoTitle: FormControl<string>;
  // callout
  calloutVariant: FormControl<string>;
  heading: FormControl<string>;
  // image / gallery
  images: WritableSignal<EditableImage[]>;
  // compare
  beforeUrl: FormControl<string>;
  afterUrl: FormControl<string>;
  beforeLabel: FormControl<string>;
  afterLabel: FormControl<string>;
  beforeUploading: WritableSignal<boolean>;
  afterUploading: WritableSignal<boolean>;
  beforeProgress: WritableSignal<number>;
  afterProgress: WritableSignal<number>;
}

let nextBlockUid = 0;
let nextImageUid = 0;

function text(value: string, max?: number): FormControl<string> {
  return new FormControl<string>(value, {
    nonNullable: true,
    validators: max != null ? [Validators.maxLength(max)] : [],
  });
}

// --- Construction -------------------------------------------------------------

export function makeBlock(type: ContentBlockType, seed?: Partial<ContentBlock>): EditableBlock {
  return {
    uid: nextBlockUid++,
    // id négatif = bloc synthétisé/non persisté : on ne le renvoie pas au back.
    id: seed?.id != null && seed.id >= 0 ? seed.id : undefined,
    type,
    markdown: text(seed?.markdown ?? '', MARKDOWN_MAX),
    code: text(seed?.code ?? '', CODE_MAX),
    language: text(seed?.language ?? 'csharp'),
    fileName: text(seed?.fileName ?? ''),
    videoUrl: text(seed?.videoUrl ?? ''),
    videoTitle: text(seed?.videoTitle ?? '', VIDEO_TITLE_MAX),
    calloutVariant: text(seed?.calloutVariant ?? ''),
    heading: text(seed?.heading ?? '', HEADING_MAX),
    images: signal<EditableImage[]>(seedImages(type, seed?.images)),
    beforeUrl: text(seed?.compare?.beforeUrl ?? ''),
    afterUrl: text(seed?.compare?.afterUrl ?? ''),
    beforeLabel: text(seed?.compare?.beforeLabel ?? '', LABEL_MAX),
    afterLabel: text(seed?.compare?.afterLabel ?? '', LABEL_MAX),
    beforeUploading: signal(false),
    afterUploading: signal(false),
    beforeProgress: signal(0),
    afterProgress: signal(0),
  };
}

/** Construit les lignes d'image initiales (image -> 1 ligne min, gallery -> les seeds). */
export function seedImages(type: ContentBlockType, seed?: MediaImage[]): EditableImage[] {
  if (type !== 'image' && type !== 'gallery') return [];
  const source = seed?.length ? seed : [{ url: '' } as MediaImage];
  const rows = source.map((img) => makeImageRow(img));
  return type === 'image' ? rows.slice(0, 1) : rows;
}

export function makeImageRow(seed?: MediaImage): EditableImage {
  return {
    uid: nextImageUid++,
    url: text(seed?.url ?? ''),
    caption: text(seed?.caption ?? '', CAPTION_MAX),
    alt: text(seed?.alt ?? '', ALT_MAX),
    uploading: signal(false),
    progress: signal(0),
    variants: signal<ImageVariants>({
      srcset: seed?.srcset,
      width: seed?.width,
      height: seed?.height,
    }),
  };
}

export function fromContentBlock(block: ContentBlock): EditableBlock {
  return makeBlock(block.type, block);
}

/** Seed d'un bloc callout : variante + heading/corps d'exemple résolus i18n. */
export function calloutSeed(
  variant: CalloutVariant,
  resolve: (key: string) => string,
): Partial<ContentBlock> {
  return {
    type: 'callout',
    calloutVariant: variant.id,
    heading: resolve(variant.headingKey),
    markdown: resolve(variant.sampleKey),
  };
}

// --- Difficulté ----------------------------------------------------------------

/** Difficulté back (1..3 | null) -> valeur du contrôle de formulaire. */
export function toDifficultyControl(value: number | null | undefined): '' | '1' | '2' | '3' {
  return value === 1 || value === 2 || value === 3 ? (String(value) as '1' | '2' | '3') : '';
}

/** Valeur du contrôle de formulaire -> difficulté back (1..3 | undefined si « aucune »). */
export function fromDifficultyControl(value: string): number | undefined {
  return value ? Number(value) : undefined;
}

// --- Projections ----------------------------------------------------------------

/** Projette un bloc éditable vers un ContentBlock (preview/lecture). */
export function toContentBlock(block: EditableBlock, index: number): ContentBlock {
  const base: ContentBlock = { id: block.id ?? -(index + 1), order: index, type: block.type };
  switch (block.type) {
    case 'markdown':
      return { ...base, markdown: block.markdown.value };
    case 'code':
      return {
        ...base,
        code: block.code.value,
        language: block.language.value,
        fileName: block.fileName.value.trim() || undefined,
      };
    case 'video': {
      const parsed = parseVideoUrl(block.videoUrl.value);
      return {
        ...base,
        videoUrl: block.videoUrl.value.trim() || undefined,
        videoTitle: block.videoTitle.value.trim() || undefined,
        videoProvider: parsed?.provider,
        videoId: parsed?.videoId,
      };
    }
    case 'callout':
      return {
        ...base,
        calloutVariant: block.calloutVariant.value || undefined,
        heading: block.heading.value.trim() || undefined,
        markdown: block.markdown.value,
      };
    case 'image':
    case 'gallery':
      return { ...base, images: collectImages(block) };
    case 'compare':
      return { ...base, compare: collectCompare(block) };
    default:
      return base;
  }
}

/** Lignes d'image -> MediaImage[] (urls non vides uniquement). */
export function collectImages(block: EditableBlock): MediaImage[] {
  return block.images()
    .map((row) => {
      const url = row.url.value.trim();
      if (!url) return null;
      const img: MediaImage = { url };
      const caption = row.caption.value.trim();
      const alt = row.alt.value.trim();
      if (caption) img.caption = caption;
      if (alt) img.alt = alt;
      const { srcset, width, height } = row.variants();
      if (srcset) img.srcset = srcset;
      if (width) img.width = width;
      if (height) img.height = height;
      return img;
    })
    .filter((img): img is MediaImage => img !== null);
}

export function collectCompare(block: EditableBlock): CompareMedia {
  const compare: CompareMedia = {
    beforeUrl: block.beforeUrl.value.trim(),
    afterUrl: block.afterUrl.value.trim(),
  };
  const beforeLabel = block.beforeLabel.value.trim();
  const afterLabel = block.afterLabel.value.trim();
  if (beforeLabel) compare.beforeLabel = beforeLabel;
  if (afterLabel) compare.afterLabel = afterLabel;
  return compare;
}

/** Projette un bloc éditable vers le DTO d'entrée envoyé au back. */
export function toInput(block: EditableBlock, index: number): ContentBlockInput {
  const base: ContentBlockInput = { order: index, type: block.type };
  if (block.id != null) base.id = block.id;
  switch (block.type) {
    case 'markdown':
      return { ...base, markdown: block.markdown.value };
    case 'code':
      return {
        ...base,
        code: block.code.value,
        language: block.language.value,
        fileName: block.fileName.value.trim() || undefined,
      };
    case 'video': {
      const parsed = parseVideoUrl(block.videoUrl.value);
      return {
        ...base,
        videoUrl: block.videoUrl.value.trim() || undefined,
        videoTitle: block.videoTitle.value.trim(),
        videoProvider: parsed?.provider,
        videoId: parsed?.videoId,
      };
    }
    case 'callout':
      return {
        ...base,
        calloutVariant: block.calloutVariant.value || undefined,
        heading: block.heading.value.trim() || undefined,
        markdown: block.markdown.value,
      };
    case 'image':
    case 'gallery':
      return { ...base, images: collectImages(block) };
    case 'compare':
      return { ...base, compare: collectCompare(block) };
    default:
      return base;
  }
}

/** Apercu live d'une seule image (bloc image). */
export function imagePreview(row: EditableImage): MediaImage {
  const { srcset, width, height } = row.variants();
  return {
    url: row.url.value.trim(),
    caption: row.caption.value.trim() || undefined,
    alt: row.alt.value.trim() || undefined,
    srcset: srcset || undefined,
    width: width || undefined,
    height: height || undefined,
  };
}

/** Apercu live du bloc compare (null si une url manque). */
export function comparePreview(block: EditableBlock): CompareMedia | null {
  const before = block.beforeUrl.value.trim();
  const after = block.afterUrl.value.trim();
  if (!before || !after) return null;
  return collectCompare(block);
}

// --- Validation ------------------------------------------------------------------

export function blockHasError(block: EditableBlock): boolean {
  if (block.type === 'markdown') return block.markdown.invalid;
  if (block.type === 'code') return block.code.invalid;
  if (block.type === 'video') {
    const url = block.videoUrl.value.trim();
    return !block.videoTitle.value.trim() || block.videoTitle.invalid || (!!url && !parseVideoUrl(url));
  }
  if (block.type === 'callout') {
    return !getCalloutVariant(block.calloutVariant.value) || block.heading.invalid || block.markdown.invalid;
  }
  if (block.type === 'image') {
    const rows = block.images();
    const first = rows[0];
    return !first || !first.url.value.trim() || rows.some((r) => r.caption.invalid || r.alt.invalid);
  }
  if (block.type === 'gallery') {
    const rows = block.images();
    const filled = rows.filter((r) => r.url.value.trim());
    return filled.length === 0 || filled.length > GALLERY_MAX || rows.some((r) => r.caption.invalid || r.alt.invalid);
  }
  if (block.type === 'compare') {
    return (
      !block.beforeUrl.value.trim() ||
      !block.afterUrl.value.trim() ||
      block.beforeLabel.invalid ||
      block.afterLabel.invalid
    );
  }
  return false;
}

export function isEmptyBlock(block: EditableBlock): boolean {
  if (block.type === 'markdown') return block.markdown.value.trim().length === 0;
  if (block.type === 'code') return block.code.value.trim().length === 0;
  if (block.type === 'video') return block.videoUrl.value.trim().length === 0;
  if (block.type === 'callout') return block.markdown.value.trim().length === 0;
  if (block.type === 'image' || block.type === 'gallery') {
    return block.images().every((r) => r.url.value.trim().length === 0);
  }
  if (block.type === 'compare') {
    return block.beforeUrl.value.trim().length === 0 && block.afterUrl.value.trim().length === 0;
  }
  return false;
}

/** Une leçon est soumissible si chaque bloc est valide et non vide (et il en faut au moins un). */
export function blocksValid(blocks: readonly EditableBlock[]): boolean {
  if (blocks.length === 0) return false;
  return blocks.every((b) => !blockHasError(b) && !isEmptyBlock(b));
}

/** Marque touchés tous les contrôles saisissables d'un bloc (feedback d'erreur). */
export function markBlockTouched(block: EditableBlock): void {
  block.markdown.markAsTouched();
  block.code.markAsTouched();
  block.videoTitle.markAsTouched();
  block.videoUrl.markAsTouched();
  block.beforeUrl.markAsTouched();
  block.afterUrl.markAsTouched();
  block.images().forEach((r) => {
    r.url.markAsTouched();
    r.caption.markAsTouched();
    r.alt.markAsTouched();
  });
}
