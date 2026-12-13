import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID, signal } from '@angular/core';
import { of, throwError } from 'rxjs';

import { AdminMcp } from './admin-mcp';
import { AdminMcpRequest } from '../../../services/request/admin/admin-mcp-request';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { McpConfig, McpScope, McpTokenItem } from '../../../models/admin/mcp.model';
import { pageHeadingIssues } from '../../../../testing/page-heading';

function scope(name: string, isWrite: boolean, grantable = true): McpScope {
  const [domain, action] = name.split(':');
  return { name, domain, action, isWrite, minRole: 'ADMIN', grantable };
}

const CONFIG: McpConfig = {
  enabled: true,
  endpointPath: '/api/mcp',
  maxTokenLifetimeDays: 90,
  defaultTokenLifetimeDays: 30,
  maxActiveTokensPerOwner: 10,
  scopes: [
    scope('tutorial:read', false),
    scope('tutorial:write', true),
    scope('forum:read', false),
    scope('audit:read', false, false),
  ],
  presets: {
    read_only: ['tutorial:read', 'forum:read', 'audit:read'],
    editor: ['tutorial:read', 'tutorial:write', 'forum:read'],
    full: ['tutorial:read', 'tutorial:write', 'forum:read', 'audit:read'],
  },
  tools: [],
};

function makeToken(over: Partial<McpTokenItem> = {}): McpTokenItem {
  return {
    id: 1,
    name: 'Claude Code',
    displayPrefix: 'pvzfmcp_abcdefgh',
    scopes: ['tutorial:read'],
    effectiveScopes: ['tutorial:read'],
    readOnly: false,
    allowedIps: [],
    createdAt: '2026-12-01T00:00:00Z',
    expiresAt: '2026-12-31T00:00:00Z',
    revokedAt: null,
    lastUsedAt: null,
    lastUsedIp: null,
    useCount: 0,
    status: 'active',
    owner: { id: 1, slug: 'admin', username: 'Admin' },
    ...over,
  };
}

describe('AdminMcp (logic)', () => {
  let mcp: jasmine.SpyObj<AdminMcpRequest>;
  let toaster: jasmine.SpyObj<ToastService>;

  function build(browser = true): AdminMcp {
    mcp = jasmine.createSpyObj<AdminMcpRequest>('AdminMcpRequest', [
      'getConfig', 'getTokens', 'createToken', 'revokeToken', 'getUsage', 'endpointUrl',
    ]);
    mcp.getConfig.and.returnValue(of(CONFIG));
    mcp.getTokens.and.returnValue(of([makeToken()]));
    mcp.endpointUrl.and.callFake((path: string) => `https://modding.example${path}`);
    mcp.getUsage.and.returnValue(of({ entries: [], hasMore: false }));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);

    TestBed.configureTestingModule({
      imports: [AdminMcp],
      providers: [
        ...commonTestProviders(),
        { provide: AdminMcpRequest, useValue: mcp },
        { provide: ToastService, useValue: toaster },
        { provide: AuthService, useValue: { isSuperAdminSignal: signal(false) } },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
      ],
    });

    const c = TestBed.createComponent(AdminMcp).componentInstance;
    c.ngOnInit();
    return c;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('SSR : aucune requête', () => {
    build(false);
    expect(mcp.getConfig).not.toHaveBeenCalled();
    expect(mcp.getTokens).not.toHaveBeenCalled();
  });

  it('charge la configuration, les jetons et groupe les scopes par domaine', () => {
    const c = build();
    expect(c.tokens().length).toBe(1);
    expect(c.formDays()).toBe(30);
    expect(c.scopeGroups().map((g) => g.domain)).toEqual(['tutorial', 'forum', 'audit']);
  });

  it("instructions : origine réelle et jeton fictif tant qu'aucun secret n'est émis", () => {
    const c = build();
    expect(c.endpoint()).toBe('https://modding.example/api/mcp');
    expect(c.claudeCodeCommand()).toBe(
      'claude mcp add --transport http pvzf-modding https://modding.example/api/mcp ' +
        '--header "Authorization: Bearer <MCP_TOKEN>"',
    );
    const json = JSON.parse(c.jsonConfig());
    expect(json.mcpServers['pvzf-modding']).toEqual({
      type: 'http',
      url: 'https://modding.example/api/mcp',
      headers: { Authorization: 'Bearer <MCP_TOKEN>' },
    });
  });

  it("préréglage : ne retient que les scopes attribuables, lecture seule retire l'écriture", () => {
    const c = build();
    c.openForm();

    c.applyPreset('full');
    expect([...c.formScopes()].sort()).toEqual(['forum:read', 'tutorial:read', 'tutorial:write']);
    expect(c.formReadOnly()).toBeFalse();

    c.setReadOnly(true);
    expect(c.formScopes().has('tutorial:write')).toBeFalse();
    expect(c.isScopeSelectable(CONFIG.scopes[1])).toBeFalse();

    c.applyPreset('read_only');
    expect(c.formReadOnly()).toBeTrue();
    expect([...c.formScopes()].sort()).toEqual(['forum:read', 'tutorial:read']);
  });

  it('validation : nom, au moins un scope, durée dans la borne', () => {
    const c = build();
    c.openForm();
    expect(c.formValid()).toBeFalse();
    c.formName.set('agent');
    c.toggleScope(CONFIG.scopes[0]);
    expect(c.formValid()).toBeTrue();
    c.formDays.set(91);
    expect(c.formValid()).toBeFalse();
  });

  it("création : envoie la requête, garde le secret pour l'affichage unique et l'injecte dans les extraits", async () => {
    const c = build();
    mcp.createToken.and.returnValue(of({ token: makeToken({ id: 2 }), secret: 'pvzfmcp_SECRET' }));
    c.openForm();
    c.formName.set('  agent  ');
    c.toggleScope(CONFIG.scopes[0]);
    c.formIps.set('10.0.0.0/8, 203.0.113.5\n');

    await c.submit();

    expect(mcp.createToken).toHaveBeenCalledWith({
      name: 'agent',
      scopes: ['tutorial:read'],
      expiresInDays: 30,
      readOnly: false,
      allowedIps: ['10.0.0.0/8', '203.0.113.5'],
    });
    expect(c.created()?.secret).toBe('pvzfmcp_SECRET');
    expect(c.formOpen()).toBeFalse();
    expect(c.claudeCodeCommand()).toContain('Bearer pvzfmcp_SECRET');

    c.dismissSecret();
    expect(c.claudeCodeCommand()).toContain('Bearer <MCP_TOKEN>');
  });

  it('création en échec : message serveur relayé', async () => {
    const c = build();
    mcp.createToken.and.returnValue(throwError(() => ({ error: { message: 'Limite atteinte' } })));
    c.openForm();
    c.formName.set('agent');
    c.toggleScope(CONFIG.scopes[0]);

    await c.submit();

    expect(toaster.error).toHaveBeenCalledWith('Limite atteinte');
    expect(c.created()).toBeNull();
  });

  it('révocation : confirmation requise', async () => {
    const c = build();
    mcp.revokeToken.and.returnValue(of({ message: 'ok' }));

    spyOn(window, 'confirm').and.returnValue(false);
    await c.revoke(makeToken());
    expect(mcp.revokeToken).not.toHaveBeenCalled();

    (window.confirm as jasmine.Spy).and.returnValue(true);
    await c.revoke(makeToken());
    expect(mcp.revokeToken).toHaveBeenCalledWith(1);
    expect(toaster.success).toHaveBeenCalled();
  });

  it('journal : déplie, pagine puis replie', () => {
    const c = build();
    mcp.getUsage.and.returnValue(
      of({ entries: [{ ts: '2026-12-01T00:00:00Z', action: 'MCP_TOOL_CALL', message: 'token=1 tool=x', ip: null }], hasMore: true }),
    );

    c.toggleUsage(makeToken());
    expect(mcp.getUsage).toHaveBeenCalledWith(1, 20, 0);
    expect(c.usageHasMore()).toBeTrue();

    c.loadUsage();
    expect(mcp.getUsage).toHaveBeenCalledWith(1, 20, 1);
    expect(c.usageEntries().length).toBe(2);

    c.toggleUsage(makeToken());
    expect(c.usageTokenId()).toBeNull();
  });

  it('libellé de scope : clé i18n dérivée du nom', () => {
    const c = build();
    expect(c.scopeLabelKey('tutorial:read')).toBe('admin.mcp.scope.tutorial_read');
  });

  it('rend un h1 unique, cible du aria-labelledby du main', () => {
    build();
    const fixture = TestBed.createComponent(AdminMcp);
    fixture.detectChanges();
    expect(pageHeadingIssues(fixture.nativeElement as HTMLElement)).toEqual([]);
  });
});
