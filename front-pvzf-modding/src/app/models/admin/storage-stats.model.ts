/** Instantané d'occupation de `wwwroot` renvoyé par `GET /api/admin/storage`. */
export interface StorageStats {
  totalBytes: number;
  totalFiles: number;
  folders: StorageFolderStat[];
  extensions: StorageExtensionStat[];
  topFiles: StorageFileStat[];
  computedAtUtc: string;
  fromCache: boolean;
}

export interface StorageFolderStat {
  path: string;
  bytes: number;
  files: number;
}

export interface StorageExtensionStat {
  extension: string;
  bytes: number;
  files: number;
}

export interface StorageFileStat {
  path: string;
  bytes: number;
}

// ===== FIX-4 : visualisation des images stockées =====

/**
 * Image stockée sous `wwwroot` (GET /api/admin/storage/images), tri date desc.
 * `url` est prête à l'affichage (plein format + miniature lazy) ; `relativePath` reste sous wwwroot.
 */
export interface StorageImageItem {
  relativePath: string;
  url: string;
  bytes: number;
  lastModifiedUtc: string;
}

// ===== Feature 38 : explorateur de fichiers wwwroot =====

/**
 * Entrée (dossier ou fichier) d'un répertoire de `wwwroot`
 * (GET /api/admin/storage/browse). `relativePath` utilise toujours '/' et est
 * réutilisable tel quel comme query param. Les dossiers ont `bytes=0`, `ext=null`.
 */
export interface StorageBrowseItem {
  name: string;
  relativePath: string;
  isDir: boolean;
  bytes: number;
  lastModifiedUtc: string;
  ext?: string | null;
}

/** Segment de fil d'Ariane (« wwwroot » → segments cumulés ; la racine a `path=""`). */
export interface StorageBreadcrumb {
  name: string;
  path: string;
}

/** Réponse paginée d'un parcours de répertoire `wwwroot`. */
export interface StorageBrowseResponse {
  items: StorageBrowseItem[];
  totalCount: number;
  currentPath: string;
  breadcrumbs: StorageBreadcrumb[];
}
