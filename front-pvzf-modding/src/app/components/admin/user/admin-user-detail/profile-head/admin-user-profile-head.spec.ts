import { TestBed } from '@angular/core/testing';
import { ComponentFixture } from '@angular/core/testing';

import { AdminUserProfileHead } from './admin-user-profile-head';
import { commonTestProviders } from '../../../../../../testing/test-setup';
import { Roles } from '../../../../../models/user/roles';
import { UserModel } from '../../../../../models/user/user.model';
import { pageHeadingIssues } from '../../../../../../testing/page-heading';

function makeUser(over: Partial<UserModel> = {}): UserModel {
  return {
    id: 42,
    email: 'target@pvz.test',
    username: 'target',
    role: Roles.User,
    ...over,
  } as UserModel;
}

describe('AdminUserProfileHead', () => {
  function build(user: UserModel = makeUser()): { fixture: ComponentFixture<AdminUserProfileHead>; c: AdminUserProfileHead } {
    TestBed.configureTestingModule({
      imports: [AdminUserProfileHead],
      providers: [...commonTestProviders()],
    });
    const fixture = TestBed.createComponent(AdminUserProfileHead);
    fixture.componentRef.setInput('user', user);
    fixture.componentRef.setInput('activeTab', 'details');
    return { fixture, c: fixture.componentInstance };
  }

  afterEach(() => TestBed.resetTestingModule());

  it('rolePillClass mappe les rôles sur les pills de la charte', () => {
    const { c } = build();
    expect(c.rolePillClass(Roles.Admin)).toBe('role-admin');
    expect(c.rolePillClass(Roles.SuperAdmin)).toBe('role-admin');
    expect(c.rolePillClass(Roles.Moddeur)).toBe('role-moddeur');
    expect(c.rolePillClass(Roles.Moderateur)).toBe('role-moddeur');
    expect(c.rolePillClass(Roles.User)).toBe('role-user');
  });

  it('statusPillClass distingue banni et actif', () => {
    const { c } = build();
    expect(c.statusPillClass(Roles.Banned)).toBe('st-banned');
    expect(c.statusPillClass(Roles.User)).toBe('st-active');
  });

  it('initial produit le monogramme', () => {
    const { c } = build();
    expect(c.initial(makeUser({ username: 'bob' }))).toBe('B');
    expect(c.initial(makeUser({ username: '', email: 'zed@pvz.test' }))).toBe('Z');
  });

  it('createdAt lit défensivement la date d inscription hors UserModel', () => {
    const { fixture, c } = build(makeUser({ createdAt: '2026-01-01T00:00:00Z' } as Partial<UserModel>));
    expect(c.createdAt()).toBe('2026-01-01T00:00:00Z');
    fixture.componentRef.setInput('user', makeUser());
    expect(c.createdAt()).toBeNull();
  });

  it('selectTab émet l onglet choisi vers le parent', () => {
    const { c } = build();
    const emitted: string[] = [];
    c.tabSelect.subscribe((tab) => emitted.push(tab));
    c.selectTab('media');
    c.selectTab('activity');
    expect(emitted).toEqual(['media', 'activity']);
  });

  it('le nom du membre est le h1 de la fiche (cible du aria-labelledby de la page)', () => {
    const { fixture } = build();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    expect(pageHeadingIssues(host)).toEqual([]);
    expect(host.querySelector('h1')?.id).toBe('admin-user-title');
  });
});
