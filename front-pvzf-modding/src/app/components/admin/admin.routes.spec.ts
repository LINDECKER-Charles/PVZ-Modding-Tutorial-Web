import { Route } from '@angular/router';

import { ADMIN_ROUTES } from './admin.routes';
import { isAdminGuard } from '../../guards/is-admin.guard';

describe('ADMIN_ROUTES', () => {
  const child = (path: string): Route | undefined => ADMIN_ROUTES[0].children?.find((r) => r.path === path);

  it('signalements ouverts aux modérateurs (aucun guard ADMIN)', () => {
    expect(child('reports')?.canActivate ?? []).not.toContain(isAdminGuard);
  });

  it('file de modération réservée ADMIN+ (API /admin/moderation et brouillons ADMIN+)', () => {
    expect(child('moderation')?.canActivate).toContain(isAdminGuard);
  });
});
