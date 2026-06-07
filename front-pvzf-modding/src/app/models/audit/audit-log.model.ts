export interface AuditLogEntry {
  ts: string;
  action: string;
  userId?: number | null;
  method?: string | null;
  path?: string | null;
  status?: number | null;
  ip?: string | null;
  ua?: string | null;
  message?: string | null;
}

export interface AuditLogPage {
  entries: AuditLogEntry[];
  hasMore: boolean;
}

export interface AuditLogQuery {
  userId?: number;
  action?: string;
  methods?: string[];
  path?: string;
  ip?: string;
  status?: number;
  from?: string;
  to?: string;
  limit?: number;
  offset?: number;
}
