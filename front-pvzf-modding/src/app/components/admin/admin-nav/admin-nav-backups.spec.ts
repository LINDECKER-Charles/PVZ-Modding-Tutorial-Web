import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { AdminNav } from './admin-nav';
import { AuthService } from '../../../services/request/auth.service';
import { commonTestProviders } from '../../../../testing/test-setup';

/** Entrée « Sauvegardes » : visible du seul SUPER_ADMIN (l'API la refuse aux autres). */
describe('AdminNav — entrée Sauvegardes', () => {
  function render(superAdmin: boolean): HTMLElement {
    TestBed.configureTestingModule({
      imports: [AdminNav],
      providers: [
        ...commonTestProviders(),
        {
          provide: AuthService,
          useValue: { isAdminSignal: signal(true), isSuperAdminSignal: signal(superAdmin) },
        },
      ],
    });
    const fixture = TestBed.createComponent(AdminNav);
    fixture.componentInstance.isOpen.set(true);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('affichée pour un super-admin', () => {
    expect(render(true).textContent).toContain('admin.nav.backups');
  });

  it('masquée pour un admin', () => {
    expect(render(false).textContent).not.toContain('admin.nav.backups');
  });
});
