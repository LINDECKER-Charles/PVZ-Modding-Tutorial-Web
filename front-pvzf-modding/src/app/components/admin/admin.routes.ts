import { Routes } from '@angular/router';
import {AdminLayout} from './admin-layout/admin-layout';
import {AdminDashboard} from './admin-dashboard/admin-dashboard';
import {AdminUsers} from './action/admin-users/admin-users';
import {AdminUserDetail} from './user/admin-user-detail/admin-user-detail';
import {AdminAuditLogs} from './audit-logs/admin-audit-logs';
import {AdminModeration} from './moderation/admin-moderation';
import {DevTest} from './dev-test/dev-test';

export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    component: AdminLayout,
    children: [
      { path: '', redirectTo: 'general', pathMatch: 'full' },
      { path: 'general', component: AdminDashboard },
      { path: 'users', component: AdminUsers },
      { path: 'user/:email', component: AdminUserDetail },
      { path: 'moderation', component: AdminModeration },
      { path: 'audit-logs', component: AdminAuditLogs },
      { path: 'dev-test', component: DevTest }
    ]
  }
];
