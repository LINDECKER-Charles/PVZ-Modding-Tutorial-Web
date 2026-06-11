import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminUserModerationPanel } from './admin-user-moderation-panel';
import { commonTestProviders } from '../../../../../../testing/test-setup';
import { Roles } from '../../../../../models/user/roles';
import { UserModel } from '../../../../../models/user/user.model';

function makeUser(over: Partial<UserModel> = {}): UserModel {
  return {
    id: 42,
    email: 'target@pvz.test',
    username: 'target',
    role: Roles.User,
    ...over,
  } as UserModel;
}

describe('AdminUserModerationPanel', () => {
  function build(opts: { user?: UserModel; actorRole?: string; canModerate?: boolean } = {}): {
    fixture: ComponentFixture<AdminUserModerationPanel>;
    c: AdminUserModerationPanel;
  } {
    TestBed.configureTestingModule({
      imports: [AdminUserModerationPanel],
      providers: [...commonTestProviders()],
    });
    const fixture = TestBed.createComponent(AdminUserModerationPanel);
    fixture.componentRef.setInput('user', opts.user ?? makeUser());
    fixture.componentRef.setInput('actorRole', opts.actorRole ?? Roles.Admin);
    fixture.componentRef.setInput('canModerate', opts.canModerate ?? true);
    return { fixture, c: fixture.componentInstance };
  }

  afterEach(() => TestBed.resetTestingModule());

  it('expose les drapeaux de rôle de la cible', () => {
    const { fixture, c } = build({ user: makeUser({ role: Roles.Moderateur }) });
    expect(c.isTargetModerator()).toBeTrue();
    expect(c.isTargetUser()).toBeFalse();
    fixture.componentRef.setInput('user', makeUser({ role: Roles.Banned }));
    expect(c.isTargetFrozen()).toBeTrue();
    fixture.componentRef.setInput('user', makeUser({ role: Roles.Admin }));
    expect(c.isTargetAdmin()).toBeTrue();
    fixture.componentRef.setInput('user', makeUser({ role: Roles.Moddeur }));
    expect(c.isTargetModder()).toBeTrue();
  });

  it('canGrantRole exige un surclassement strict du rôle accordé', () => {
    const { c } = build({ actorRole: Roles.Admin, canModerate: true });
    expect(c.canGrantRole(Roles.Moddeur)).toBeTrue();
    expect(c.canGrantRole(Roles.Moderateur)).toBeTrue();
    expect(c.canGrantRole(Roles.Admin)).toBeFalse(); // ADMIN ne peut pas accorder ADMIN
  });

  it('canGrantRole est bloqué quand canModerate est faux', () => {
    const { c } = build({ actorRole: Roles.Admin, canModerate: false });
    expect(c.canGrantRole(Roles.Moddeur)).toBeFalse();
  });

  it('émet les actions de modération vers le parent', () => {
    const { c } = build();
    const bans: boolean[] = [];
    const roles: string[] = [];
    let deletes = 0;
    let freezes = 0;
    let unfreezes = 0;
    c.ban.subscribe((b) => bans.push(b));
    c.roleChange.subscribe((r) => roles.push(r));
    c.deleteAccount.subscribe(() => deletes++);
    c.freezeRequest.subscribe(() => freezes++);
    c.unfreezeRequest.subscribe(() => unfreezes++);

    c.ban.emit(true);
    c.ban.emit(false);
    c.roleChange.emit(Roles.Moddeur);
    c.deleteAccount.emit();
    c.freezeRequest.emit();
    c.unfreezeRequest.emit();

    expect(bans).toEqual([true, false]);
    expect(roles).toEqual([Roles.Moddeur]);
    expect(deletes).toBe(1);
    expect(freezes).toBe(1);
    expect(unfreezes).toBe(1);
  });
});
