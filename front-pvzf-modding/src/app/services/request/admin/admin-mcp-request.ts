import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import {
  CreateMcpTokenRequest,
  McpConfig,
  McpTokenCreated,
  McpTokenItem,
  McpUsagePage,
} from '../../../models/admin/mcp.model';

/** Client de `api/admin/mcp` : configuration MCP et jetons d'accès des IA. */
@Injectable({ providedIn: 'root' })
export class AdminMcpRequest extends AbstractRequestService {
  /** URL absolue du point d'accès MCP, à donner aux clients IA (origine publique réelle). */
  public endpointUrl(endpointPath: string): string {
    return `${this.baseUrl.replace(/\/api$/, '')}${endpointPath}`;
  }

  public getConfig(): Observable<McpConfig> {
    return this.httpGet<McpConfig>(API.adminMcp.config);
  }

  /** `allOwners` n'a d'effet que pour un SUPER_ADMIN (filtré côté serveur). */
  public getTokens(allOwners = false): Observable<McpTokenItem[]> {
    return this.httpGet<McpTokenItem[]>(API.adminMcp.tokens, { all: allOwners || undefined });
  }

  public createToken(request: CreateMcpTokenRequest): Observable<McpTokenCreated> {
    return this.httpPost<McpTokenCreated>(API.adminMcp.tokens, request);
  }

  public revokeToken(id: number): Observable<{ message: string }> {
    return this.httpDelete<{ message: string }>(API.adminMcp.token(id));
  }

  public getUsage(id: number, limit: number, offset: number): Observable<McpUsagePage> {
    return this.httpGet<McpUsagePage>(API.adminMcp.usage(id), { limit, offset });
  }
}
