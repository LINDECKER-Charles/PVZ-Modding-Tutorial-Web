import { Routes } from '@angular/router';
import {AdminLayout} from './admin-layout/admin-layout';
import {AdminDashboard} from './admin-dashboard/admin-dashboard';
import {AdminUsers} from './action/admin-users/admin-users';
import {AdminUserDetail} from './user/admin-user-detail/admin-user-detail';
import {AdminAuditLogs} from './audit-logs/admin-audit-logs';
import {AdminMcp} from './mcp/admin-mcp';
import {AdminModeration} from './moderation/admin-moderation';
import {AdminReports} from './reports/admin-reports';
import {AdminContact} from './contact/admin-contact';
import {AdminLogsDownload} from './logs-download/logs-download';
import {AdminStorageStats} from './storage-stats/storage-stats';
import {DevTest} from './dev-test/dev-test';
import {AdminAnalytics} from './analytics/admin-analytics';
import {LangDetectionTest} from './dev-test/lang-detection-test/lang-detection-test';
import { isAdminGuard } from '../../guards/is-admin.guard';
import {AdminBackups} from './backups/admin-backups';
import { isSuperAdminGuard } from '../../guards/is-super-admin.guard';

// L'espace /admin est accessible aux MODÉRATEUR+ (cf. app.routes.ts) ; les sections
// purement administratives (utilisateurs, audit, logs, stockage, dev) sont restreintes
// à ADMIN+ via isAdminGuard. Les signalements restent ouverts aux modérateurs ; la file
// « moderation » (brouillons à relire) est ADMIN+ comme son API et la règle des brouillons.
export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    component: AdminLayout,
    children: [
      { path: '', redirectTo: 'overview', pathMatch: 'full' },
      // Vue d'ensemble : `overview` (maquette) + alias `general` (rétro-compat),
      // portés par AdminDashboard jusqu'au rebranchage par l'agent de la vue.
      { path: 'overview', component: AdminDashboard, canActivate: [isAdminGuard] },
      { path: 'general', component: AdminDashboard, canActivate: [isAdminGuard] },
      { path: 'analytics', component: AdminAnalytics, canActivate: [isAdminGuard] },
      { path: 'users', component: AdminUsers, canActivate: [isAdminGuard] },
      { path: 'user/:email', component: AdminUserDetail, canActivate: [isAdminGuard] },
      { path: 'moderation', component: AdminModeration, canActivate: [isAdminGuard] },
      { path: 'reports', component: AdminReports },
      // Demandes du formulaire de contact (feature 21) : back-office ADMIN+.
      { path: 'contact', component: AdminContact, canActivate: [isAdminGuard] },
      { path: 'audit-logs', component: AdminAuditLogs, canActivate: [isAdminGuard] },
      // Connexions IA (MCP) : jetons d'accès des IA, ADMIN+.
      { path: 'mcp', component: AdminMcp, canActivate: [isAdminGuard] },
      { path: 'logs-download', component: AdminLogsDownload, canActivate: [isAdminGuard] },
      { path: 'storage', component: AdminStorageStats, canActivate: [isAdminGuard] },
      // Sauvegardes hors hôte : état, instantané à la demande. SUPER_ADMIN seulement.
      { path: 'backups', component: AdminBackups, canActivate: [isSuperAdminGuard] },
      // Diagnostic i18n : promu en vue de 1er niveau ; ancienne route `dev-test` conservée.
      { path: 'i18n-diagnostic', component: LangDetectionTest, canActivate: [isAdminGuard] },
      { path: 'dev-test', component: DevTest, canActivate: [isAdminGuard] }
    ]
  }
];
