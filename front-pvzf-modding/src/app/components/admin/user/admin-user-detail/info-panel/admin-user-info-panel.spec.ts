import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminUserInfoPanel } from './admin-user-info-panel';
import { commonTestProviders } from '../../../../../../testing/test-setup';
import { Roles } from '../../../../../models/user/roles';
import { UserModel } from '../../../../../models/user/user.model';
import { extraField, rolePillClass } from '../admin-user-detail.utils';

function makeUser(over: Partial<UserModel> = {}): UserModel {
  return {
    id: 42,
    email: 'target@pvz.test',
    username: 'target',
    role: Roles.User,
    ...over,
  } as UserModel;
}

describe('AdminUserInfoPanel', () => {
  function build(user: UserModel = makeUser()): { fixture: ComponentFixture<AdminUserInfoPanel>; c: AdminUserInfoPanel } {
    TestBed.configureTestingModule({
      imports: [AdminUserInfoPanel],
      providers: [...commonTestProviders()],
    });
    const fixture = TestBed.createComponent(AdminUserInfoPanel);
    fixture.componentRef.setInput('user', user);
    return { fixture, c: fixture.componentInstance };
  }

  afterEach(() => TestBed.resetTestingModule());

  it('extra lit défensivement les champs d affichage hors UserModel', () => {
    const { c } = build(makeUser({ language: 'fr', createdAt: '2026-01-01T00:00:00Z' } as Partial<UserModel>));
    expect(c.extra('language')).toBe('fr');
    expect(c.extra('createdAt')).toBe('2026-01-01T00:00:00Z');
    expect(c.extra('lastActivity')).toBeNull();
  });

  it('extraField tolère un utilisateur absent ou des valeurs non string', () => {
    expect(extraField(null, 'language')).toBeNull();
    expect(extraField(makeUser({ language: '' } as Partial<UserModel>), 'language')).toBeNull();
    expect(extraField(makeUser({ language: 7 } as unknown as Partial<UserModel>), 'language')).toBeNull();
  });

  it('rolePillClass mappe les rôles sur les pills de la charte', () => {
    const { c } = build();
    expect(c.rolePillClass(Roles.Admin)).toBe('role-admin');
    expect(c.rolePillClass(Roles.User)).toBe('role-user');
    expect(rolePillClass(Roles.Moderateur)).toBe('role-moddeur');
  });
});
