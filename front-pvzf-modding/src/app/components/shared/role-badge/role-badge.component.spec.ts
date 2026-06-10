import { ComponentFixture, TestBed } from '@angular/core/testing';

import { RoleBadgeComponent } from './role-badge.component';
import { Roles } from '../../../models/user/roles';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('RoleBadgeComponent', () => {
  let fixture: ComponentFixture<RoleBadgeComponent>;
  let component: RoleBadgeComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RoleBadgeComponent],
      providers: [...commonTestProviders()],
    }).compileComponents();

    fixture = TestBed.createComponent(RoleBadgeComponent);
    component = fixture.componentInstance;
  });

  const badge = () =>
    fixture.nativeElement.querySelector('.role-badge') as HTMLElement | null;

  function render(role: string | null): void {
    component.role = role;
    fixture.detectChanges();
  }

  it('crée le composant', () => {
    expect(component).toBeTruthy();
  });

  it("n'affiche aucun chip pour USER, BANNED ou null", () => {
    for (const role of [Roles.User, Roles.Banned, null]) {
      render(role);
      expect(badge()).toBeNull();
    }
  });

  it('affiche un chip modder/admin/super-admin avec la classe de tier', () => {
    render(Roles.Moddeur);
    expect(badge()?.classList).toContain('role-badge-moddeur');

    render(Roles.Admin);
    expect(badge()?.classList).toContain('role-badge-admin');

    render(Roles.SuperAdmin);
    expect(badge()?.classList).toContain('role-badge-super-admin');
  });

  it('rend la clé i18n du rôle (libellé textuel, pas couleur seule)', () => {
    render(Roles.Moddeur);
    expect(badge()?.textContent?.trim()).toBe('common.role.MODDEUR');
  });
});
