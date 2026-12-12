/**
 * Onglet Sauvegardes (super-admin) — miroir de `BackupStatusResponse` côté API
 * (`GET /api/admin/backups`). Énumérations en snake_case (JsonStringEnumConverter).
 */
export type BackupContent = 'database' | 'media';
export type BackupTrigger = 'nightly' | 'manual';
export type BackupSource = 'infra_vps' | 'application';
export type BackupStep = 'backup' | 'retention' | 'restore' | 'check';

/** Dernière copie réussie d'une donnée, toutes sources confondues. */
export interface BackupFreshness {
  lastSuccessAt: string | null;
  source: BackupSource | null;
  bytes: number | null;
  ageHours: number | null;
  late: boolean;
}

export interface BackupArchiveItem {
  key: string;
  content: BackupContent;
  trigger: BackupTrigger;
  bytes: number;
  createdAt: string;
}

/** Ligne du journal `backup_run` écrite par la passe nocturne d'infra-vps. */
export interface BackupJournalItem {
  id: number;
  base: string | null;
  step: BackupStep;
  startedAt: string;
  finishedAt: string;
  succeeded: boolean;
  bytesRead: number | null;
  bytesAdded: number | null;
  repositoryBytes: number | null;
  detail: string | null;
}

export interface BackupLastRun {
  trigger: BackupTrigger;
  startedAt: string;
  finishedAt: string;
  succeeded: boolean;
  archives: number;
  bytes: number;
  pruned: number;
  error: string | null;
}

export interface BackupRunState {
  running: boolean;
  trigger: BackupTrigger | null;
  startedAt: string | null;
  lastRun: BackupLastRun | null;
}

export interface BackupStatus {
  configured: boolean;
  nightlyEnabled: boolean;
  nightlyDatabase: boolean;
  environment: string | null;
  bucket: string | null;
  scheduleHourUtc: number;
  retentionDays: number;
  lateAfterHours: number;
  database: BackupFreshness;
  media: BackupFreshness;
  run: BackupRunState;
  archives: BackupArchiveItem[];
  journal: BackupJournalItem[];
  lastRestoreCheckAt: string | null;
  storeError: string | null;
}
