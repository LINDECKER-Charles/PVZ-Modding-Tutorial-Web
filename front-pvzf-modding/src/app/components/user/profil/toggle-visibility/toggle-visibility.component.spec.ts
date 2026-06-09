import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { ToggleVisibilityComponent } from './toggle-visibility.component';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { UserModel } from '../../../../models/user/user.model';
import { commonTestProviders } from '../../../../../testing/test-setup';

function user(p: Partial<UserModel>): UserModel {
  return { slug: 'john', isPublic: false, role: 'USER', ...p } as UserModel;
}

describe('ToggleVisibilityComponent', () => {
  let fixture: ComponentFixture<ToggleVisibilityComponent>;
  let component: ToggleVisibilityComponent;
  let userSvc: jasmine.SpyObj<UserRequestService>;

  async function setup(getUserReturn = of(user({ isPublic: false }))) {
    userSvc.getUser.and.returnValue(getUserReturn);
    fixture = TestBed.createComponent(ToggleVisibilityComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(async () => {
    userSvc = jasmine.createSpyObj<UserRequestService>('UserRequestService', [
      'getUser',
      'patchUserVisibility',
    ]);

    await TestBed.configureTestingModule({
      imports: [ToggleVisibilityComponent, TranslateModule.forRoot()],
      providers: [
        ...commonTestProviders(),
        { provide: UserRequestService, useValue: userSvc },
      ],
    }).compileComponents();

    const t = TestBed.inject(TranslateService);
    spyOn(t, 'instant').and.callFake((k: string | string[]) => k as string);
  });

  it('charge l\'état initial', async () => {
    await setup(of(user({ isPublic: true, slug: 'john' })));
    expect(component.isPublic()).toBeTrue();
    expect(component.slug()).toBe('john');
    expect(component.isInitialLoading()).toBeFalse();
  });

  it('erreur de chargement', async () => {
    await setup(throwError(() => new Error('boom')));
    expect(component.error()).toBe('profile.visibility.errorLoad');
    expect(component.isInitialLoading()).toBeFalse();
  });

  it('toggle vers public -> message succès public', async () => {
    await setup(of(user({ isPublic: false })));
    userSvc.patchUserVisibility.and.returnValue(of({ message: 'ok', isPublic: true }));
    component.toggle();
    expect(userSvc.patchUserVisibility).toHaveBeenCalledWith(true);
    expect(component.isPublic()).toBeTrue();
    expect(component.success()).toBe('profile.visibility.successPublic');
    expect(component.isLoading()).toBeFalse();
  });

  it('toggle vers privé -> message succès privé', async () => {
    await setup(of(user({ isPublic: true })));
    userSvc.patchUserVisibility.and.returnValue(of({ message: 'ok', isPublic: false }));
    component.toggle();
    expect(userSvc.patchUserVisibility).toHaveBeenCalledWith(false);
    expect(component.success()).toBe('profile.visibility.successPrivate');
  });

  it('toggle : erreur serveur -> message mappé', async () => {
    await setup(of(user({ isPublic: false })));
    userSvc.patchUserVisibility.and.returnValue(throwError(() => ({ error: { message: 'KO' } })));
    component.toggle();
    expect(component.error()).toBe('KO');
    expect(component.isLoading()).toBeFalse();
  });
});
