/**
 * Connexions IA (MCP) — contrats de `api/admin/mcp` (AdminMcpController).
 * Le secret d'un jeton n'existe côté client qu'une fois, dans `McpTokenCreated`.
 */

export type McpTokenStatus = 'active' | 'expired' | 'revoked' | 'suspended';

export interface McpTokenOwner {
  id: number;
  slug: string;
  username: string | null;
}

export interface McpTokenItem {
  id: number;
  name: string;
  /** Début non secret du jeton (`pvzfmcp_xxxxxxxx`), pour le reconnaître. */
  displayPrefix: string;
  scopes: string[];
  /** Scopes réellement actifs : accordés, plafonnés par le rôle courant du propriétaire. */
  effectiveScopes: string[];
  readOnly: boolean;
  allowedIps: string[];
  createdAt: string;
  expiresAt: string;
  revokedAt: string | null;
  lastUsedAt: string | null;
  lastUsedIp: string | null;
  useCount: number;
  status: McpTokenStatus;
  owner: McpTokenOwner;
}

export interface McpTokenCreated {
  token: McpTokenItem;
  secret: string;
}

export interface McpScope {
  name: string;
  domain: string;
  action: string;
  isWrite: boolean;
  minRole: string;
  /** Le rôle de l'administrateur courant couvre ce scope. */
  grantable: boolean;
}

export interface McpTool {
  name: string;
  scope: string;
  readOnly: boolean;
}

export interface McpConfig {
  enabled: boolean;
  endpointPath: string;
  maxTokenLifetimeDays: number;
  defaultTokenLifetimeDays: number;
  maxActiveTokensPerOwner: number;
  scopes: McpScope[];
  presets: Record<string, string[]>;
  tools: McpTool[];
}

export interface CreateMcpTokenRequest {
  name: string;
  scopes: string[];
  expiresInDays: number;
  readOnly: boolean;
  allowedIps: string[];
}

export interface McpUsageEntry {
  ts: string;
  action: string;
  message: string | null;
  ip: string | null;
}

export interface McpUsagePage {
  entries: McpUsageEntry[];
  hasMore: boolean;
}
