import type { SelectOption } from '../select/select.model';

/** Langages proposés aux extraits de code (snippets du forum, blocs de leçon). */
export const CODE_LANGUAGE_OPTIONS: readonly SelectOption<string>[] = [
  { value: 'csharp', label: 'C#' },
  { value: 'cpp', label: 'C++' },
  { value: 'lua', label: 'Lua' },
  { value: 'python', label: 'Python' },
  { value: 'js', label: 'JavaScript' },
  { value: 'ts', label: 'TypeScript' },
  { value: 'json', label: 'JSON' },
  { value: 'xml', label: 'XML' },
  { value: 'glsl', label: 'GLSL' },
  { value: 'hlsl', label: 'HLSL' },
  { value: 'bash', label: 'Bash', keywords: 'shell sh' },
  { value: 'plaintext', labelKey: 'common.plainText' },
];
