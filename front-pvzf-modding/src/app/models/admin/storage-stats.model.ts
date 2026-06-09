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
