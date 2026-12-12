import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  PLATFORM_ID,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { AdminMcpRequest } from '../../../services/request/admin/admin-mcp-request';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import {
  McpConfig,
  McpScope,
  McpTokenCreated,
  McpTokenItem,
  McpUsageEntry,
} from '../../../models/admin/mcp.model';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';

/** Groupe de scopes d'un même domaine (tutorial, forum…), dans l'ordre du catalogue serveur. */
interface ScopeGroup {
  domain: string;
  scopes: McpScope[];
}

/** Bloc de code copiable du panneau « Connecter une IA ». */
type SnippetKey = 'endpoint' | 'claudeCode' | 'json' | 'secret';

const SERVER_NAME = 'pvzf-modding';
/** Jeton fictif des extraits tant qu'aucun secret n'a été émis dans la session. */
const TOKEN_PLACEHOLDER = '<MCP_TOKEN>';
const USAGE_PAGE_SIZE = 20;
const PRESET_ORDER = ['read_only', 'editor', 'full'] as const;

/**
 * Page `/admin/mcp` (ADMIN+) : connexions d'IA par le protocole MCP.
 * Jetons d'accès (création avec scopes/préréglages/expiration/IP, secret affiché une
 * seule fois, révocation, journal d'utilisation) et instructions de connexion bâties
 * sur l'origine publique réelle de l'API. Signal-first / OnPush / SSR-safe.
 */
@Component({
  selector: 'app-admin-mcp',
  standalone: true,
  imports: [CommonModule, TranslateModule, EmptyStateComponent],
  templateUrl: './admin-mcp.html',
  styleUrl: './admin-mcp.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminMcp implements OnInit {
  private readonly platformId = inject(PLATFORM_ID);
  private readonly mcp = inject(AdminMcpRequest);
  private readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public readonly presetOrder = PRESET_ORDER;

  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);
  public readonly config = signal<McpConfig | null>(null);
  public readonly tokens = signal<McpTokenItem[]>([]);
  public readonly showAllOwners = signal(false);
  public readonly isSuperAdmin = this.auth.isSuperAdminSignal;

  // ===== Formulaire de création =====
  public readonly formOpen = signal(false);
  public readonly submitting = signal(false);
  public readonly formName = signal('');
  public readonly formDays = signal(30);
  public readonly formReadOnly = signal(false);
  public readonly formScopes = signal<ReadonlySet<string>>(new Set());
  public readonly formIps = signal('');

  /** Jeton tout juste créé : seul moment où son secret est connu du client. */
  public readonly created = signal<McpTokenCreated | null>(null);
  public readonly copied = signal<SnippetKey | null>(null);
  public readonly revokingId = signal<number | null>(null);

  // ===== Journal d'utilisation (un jeton déplié à la fois) =====
  public readonly usageTokenId = signal<number | null>(null);
  public readonly usageEntries = signal<McpUsageEntry[]>([]);
  public readonly usageHasMore = signal(false);
  public readonly usageLoading = signal(false);

  public readonly scopeGroups = computed<ScopeGroup[]>(() => {
    const groups: ScopeGroup[] = [];
    for (const scope of this.config()?.scopes ?? []) {
      let group = groups.find((g) => g.domain === scope.domain);
      if (!group) {
        group = { domain: scope.domain, scopes: [] };
        groups.push(group);
      }
      group.scopes.push(scope);
    }
    return groups;
  });

  public readonly endpoint = computed(() => {
    const config = this.config();
    return config ? this.mcp.endpointUrl(config.endpointPath) : '';
  });

  private readonly snippetToken = computed(() => this.created()?.secret ?? TOKEN_PLACEHOLDER);

  public readonly claudeCodeCommand = computed(
    () =>
      `claude mcp add --transport http ${SERVER_NAME} ${this.endpoint()} ` +
      `--header "Authorization: Bearer ${this.snippetToken()}"`,
  );

  public readonly jsonConfig = computed(() =>
    JSON.stringify(
      {
        mcpServers: {
          [SERVER_NAME]: {
            type: 'http',
            url: this.endpoint(),
            headers: { Authorization: `Bearer ${this.snippetToken()}` },
          },
        },
      },
      null,
      2,
    ),
  );

  public readonly formValid = computed(() => {
    const max = this.config()?.maxTokenLifetimeDays ?? 0;
    const days = this.formDays();
    const name = this.formName().trim();
    return (
      name.length > 0 &&
      name.length <= 100 &&
      this.formScopes().size > 0 &&
      Number.isInteger(days) &&
      days >= 1 &&
      days <= max
    );
  });

  public readonly activeCount = computed(
    () => this.tokens().filter((t) => t.status === 'active').length,
  );

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.loadConfig();
    this.reloadTokens();
  }

  public loadConfig(): void {
    this.mcp
      .getConfig()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (config) => {
          this.config.set(config);
          this.formDays.set(config.defaultTokenLifetimeDays);
        },
        error: () => this.error.set(this.translate.instant('admin.mcp.loadError')),
      });
  }

  public reloadTokens(): void {
    this.loading.set(true);
    this.error.set(null);
    this.mcp
      .getTokens(this.showAllOwners())
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (tokens) => this.tokens.set(tokens),
        error: () => this.error.set(this.translate.instant('admin.mcp.loadError')),
      });
  }

  public toggleAllOwners(): void {
    this.showAllOwners.update((v) => !v);
    this.closeUsage();
    this.reloadTokens();
  }

  // ===== Création =====

  public openForm(): void {
    this.created.set(null);
    this.formName.set('');
    this.formReadOnly.set(false);
    this.formScopes.set(new Set());
    this.formIps.set('');
    this.formDays.set(this.config()?.defaultTokenLifetimeDays ?? 30);
    this.formOpen.set(true);
  }

  public closeForm(): void {
    this.formOpen.set(false);
  }

  public isScopeSelectable(scope: McpScope): boolean {
    return scope.grantable && !(this.formReadOnly() && scope.isWrite);
  }

  public toggleScope(scope: McpScope): void {
    if (!this.isScopeSelectable(scope)) return;
    this.formScopes.update((current) => {
      const next = new Set(current);
      if (next.has(scope.name)) next.delete(scope.name);
      else next.add(scope.name);
      return next;
    });
  }

  public setReadOnly(readOnly: boolean): void {
    this.formReadOnly.set(readOnly);
    if (readOnly) this.retainSelectable();
  }

  /** Préréglage : remplace la sélection par ses scopes attribuables (lecture seule si `read_only`). */
  public applyPreset(preset: string): void {
    const names = new Set(this.config()?.presets[preset] ?? []);
    this.formReadOnly.set(preset === 'read_only');
    this.formScopes.set(
      new Set(
        (this.config()?.scopes ?? [])
          .filter((s) => names.has(s.name) && this.isScopeSelectable(s))
          .map((s) => s.name),
      ),
    );
  }

  public async submit(): Promise<void> {
    if (!this.formValid() || this.submitting()) return;
    this.submitting.set(true);
    try {
      const result = await firstValueFrom(
        this.mcp.createToken({
          name: this.formName().trim(),
          scopes: [...this.formScopes()],
          expiresInDays: this.formDays(),
          readOnly: this.formReadOnly(),
          allowedIps: this.parseIps(this.formIps()),
        }),
      );
      this.created.set(result);
      this.formOpen.set(false);
      this.toaster.success(this.translate.instant('admin.mcp.createSuccess'));
      this.reloadTokens();
    } catch (err: unknown) {
      this.toaster.error(this.errorMessage(err, 'admin.mcp.createError'));
    } finally {
      this.submitting.set(false);
    }
  }

  /** Oublie le secret affiché : il ne pourra plus être consulté. */
  public dismissSecret(): void {
    this.created.set(null);
  }

  // ===== Révocation =====

  public async revoke(token: McpTokenItem): Promise<void> {
    if (this.revokingId() !== null) return;
    if (!confirm(this.translate.instant('admin.mcp.revokeConfirm', { name: token.name }))) return;

    this.revokingId.set(token.id);
    try {
      await firstValueFrom(this.mcp.revokeToken(token.id));
      this.toaster.success(this.translate.instant('admin.mcp.revokeSuccess'));
      if (this.created()?.token.id === token.id) this.created.set(null);
      this.reloadTokens();
    } catch (err: unknown) {
      this.toaster.error(this.errorMessage(err, 'admin.mcp.revokeError'));
    } finally {
      this.revokingId.set(null);
    }
  }

  // ===== Journal d'utilisation =====

  public toggleUsage(token: McpTokenItem): void {
    if (this.usageTokenId() === token.id) {
      this.closeUsage();
      return;
    }
    this.usageTokenId.set(token.id);
    this.usageEntries.set([]);
    this.loadUsage();
  }

  public loadUsage(): void {
    const id = this.usageTokenId();
    if (id === null || this.usageLoading()) return;
    this.usageLoading.set(true);
    this.mcp
      .getUsage(id, USAGE_PAGE_SIZE, this.usageEntries().length)
      .pipe(
        finalize(() => this.usageLoading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (page) => {
          if (this.usageTokenId() !== id) return;
          this.usageEntries.update((entries) => [...entries, ...page.entries]);
          this.usageHasMore.set(page.hasMore);
        },
        error: () => this.toaster.error(this.translate.instant('admin.mcp.loadError')),
      });
  }

  private closeUsage(): void {
    this.usageTokenId.set(null);
    this.usageEntries.set([]);
    this.usageHasMore.set(false);
  }

  // ===== Presse-papiers =====

  public async copy(key: SnippetKey, text: string): Promise<void> {
    if (typeof navigator === 'undefined' || !navigator.clipboard?.writeText) {
      this.toaster.error(this.translate.instant('admin.mcp.copyError'));
      return;
    }
    try {
      await navigator.clipboard.writeText(text);
      this.copied.set(key);
      setTimeout(() => {
        if (this.copied() === key) this.copied.set(null);
      }, 2000);
    } catch {
      this.toaster.error(this.translate.instant('admin.mcp.copyError'));
    }
  }

  // ===== Présentation =====

  /** Clé i18n de la description d'un scope (`tutorial:read` -> `admin.mcp.scope.tutorial_read`). */
  public scopeLabelKey(name: string): string {
    return `admin.mcp.scope.${name.replace(':', '_')}`;
  }

  public statusClass(token: McpTokenItem): string {
    switch (token.status) {
      case 'active':
        return 'st-resolved';
      case 'suspended':
        return 'st-open';
      default:
        return 'st-rejected';
    }
  }

  public trackToken(_i: number, token: McpTokenItem): number {
    return token.id;
  }

  private parseIps(raw: string): string[] {
    return raw
      .split(/[\s,;]+/)
      .map((ip) => ip.trim())
      .filter((ip) => ip.length > 0);
  }

  private retainSelectable(): void {
    const selectable = new Set(
      (this.config()?.scopes ?? []).filter((s) => this.isScopeSelectable(s)).map((s) => s.name),
    );
    this.formScopes.update((current) => new Set([...current].filter((n) => selectable.has(n))));
  }

  private errorMessage(err: unknown, fallbackKey: string): string {
    return (
      (err as { error?: { message?: string } })?.error?.message ?? this.translate.instant(fallbackKey)
    );
  }
}
