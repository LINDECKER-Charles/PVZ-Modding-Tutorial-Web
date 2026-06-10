import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { EditSlugComponent } from './edit-slug.component';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { UserModel } from '../../../../models/user/user.model';
import { commonTestProviders } from '../../../../../testing/test-setup';

function user(p: Partial<UserModel>): UserModel {
  return {
    slug: 'john',
    role: 'USER',
    isPublic: true,
    ...p,
  } as UserModel;
}

describe('EditSlugComponent', () => {
  let fixture: ComponentFixture<EditSlugComponent>;
  let component: EditSlugComponent;
  let userSvc: jasmine.SpyObj<UserRequestService>;

  async function setup(u: UserModel) {
    userSvc.getUser.and.returnValue(of(u));
    fixture = TestBed.createComponent(EditSlugComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(async () => {
    userSvc = jasmine.createSpyObj<UserRequestService>('UserRequestService', [
      'getUser',
      'patchUserSlug',
    ]);

    await TestBed.configureTestingModule({
      imports: [EditSlugComponent, TranslateModule.forRoot()],
      providers: [
        ...commonTestProviders(),
        { provide: UserRequestService, useValue: userSvc },
      ],
    }).compileComponents();

    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
  });

  it('initialise depuis le user courant', async () => {
    await setup(user({ slug: 'john' }));
    expect(component.currentSlug()).toBe('john');
    expect(component.newSlug).toBe('john');
    expect(component.isAdmin()).toBeFalse();
  });

  it('admin détecté + pas de cooldown', async () => {
    await setup(user({ role: 'ADMIN', slug: 'boss', slugChangedAt: new Date().toISOString() }));
    expect(component.isAdmin()).toBeTrue();
    expect(component.nextAllowedAt()).toBeNull();
  });

  it('cooldown actif pour un non-admin récemment changé', async () => {
    await setup(user({ slug: 'john', slugChangedAt: new Date().toISOString() }));
    expect(component.nextAllowedAt()).not.toBeNull();
  });

  it('onSlugInput normalise (trim + lowercase)', async () => {
    await setup(user({}));
    component.onSlugInput('  HELLO  ');
    expect(component.newSlug).toBe('hello');
  });

  it('updateSlug : slug invalide -> erreur', async () => {
    await setup(user({}));
    component.newSlug = '!!';
    component.updateSlug();
    expect((component as any).state.error()).toBe('profile.editSlug.errorInvalidSlug');
    expect(userSvc.patchUserSlug).not.toHaveBeenCalled();
  });

  it('updateSlug : slug identique -> erreur', async () => {
    await setup(user({ slug: 'john' }));
    component.newSlug = 'john';
    component.updateSlug();
    expect((component as any).state.error()).toBe('profile.editSlug.errorSameSlug');
    expect(userSvc.patchUserSlug).not.toHaveBeenCalled();
  });

  it('updateSlug : succès met à jour et pose un cooldown', async () => {
    await setup(user({ slug: 'john' }));
    userSvc.patchUserSlug.and.returnValue(of({ message: 'ok', slug: 'newjohn' }));
    component.newSlug = 'newjohn';
    component.updateSlug();
    expect(userSvc.patchUserSlug).toHaveBeenCalledWith('newjohn');
    expect(component.currentSlug()).toBe('newjohn');
    expect(component.nextAllowedAt()).not.toBeNull();
  });

  it('updateSlug : erreur serveur -> message mappé', async () => {
    await setup(user({ slug: 'john' }));
    userSvc.patchUserSlug.and.returnValue(throwError(() => ({ error: { message: 'pris' } })));
    component.newSlug = 'taken';
    component.updateSlug();
    expect((component as any).state.error()).toBe('pris');
  });
});
