import { Routes } from '@angular/router';
import {AdminLayout} from './admin-layout/admin-layout';
import {AdminDashboard} from './admin-dashboard/admin-dashboard';
import {AdminUsers} from './action/admin-users/admin-users';
import {AdminUserDetail} from './user/admin-user-detail/admin-user-detail';
import {AdminAuditLogs} from './audit-logs/admin-audit-logs';
import {AdminModeration} from './moderation/admin-moderation';
import {AdminReports} from './reports/admin-reports';
import {AdminLogsDownload} from './logs-download/logs-download';
import {AdminStorageStats} from './storage-stats/storage-stats';
import {DevTest} from './dev-test/dev-test';
import { isAdminGuard } from '../../guards/is-admin.guard';

// L'espace /admin est accessible aux MODÉRATEUR+ (cf. app.routes.ts) ; les sections
// purement administratives (utilisateurs, audit, logs, stockage, dev) sont restreintes
// à ADMIN+ via isAdminGuard. La modération et les signalements restent ouverts aux modérateurs.
export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    component: AdminLayout,
    children: [
      { path: '', redirectTo: 'moderation', pathMatch: 'full' },
      { path: 'general', component: AdminDashboard, canActivate: [isAdminGuard] },
      { path: 'users', component: AdminUsers, canActivate: [isAdminGuard] },
      { path: 'user/:email', component: AdminUserDetail, canActivate: [isAdminGuard] },
      { path: 'moderation', component: AdminModeration },
      { path: 'reports', component: AdminReports },
      { path: 'audit-logs', component: AdminAuditLogs, canActivate: [isAdminGuard] },
      { path: 'logs-download', component: AdminLogsDownload, canActivate: [isAdminGuard] },
      { path: 'storage', component: AdminStorageStats, canActivate: [isAdminGuard] },
      { path: 'dev-test', component: DevTest, canActivate: [isAdminGuard] }
    ]
  }
];
