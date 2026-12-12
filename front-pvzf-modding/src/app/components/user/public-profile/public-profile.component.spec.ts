import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, ParamMap, convertToParamMap } from '@angular/router';
import { of, throwError, Subject } from 'rxjs';

import { PublicProfileComponent } from './public-profile.component';
import { UserRequestService } from '../../../services/request/user/user-request.service';
import { TopicService } from '../../../services/request/forum/topic.service';
import { ModuleService } from '../../../services/request/tutorial/module.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { Roles } from '../../../models/user/roles';
import { PublicProfileModel } from '../../../models/user/user.model';
import { PagedResult } from '../../../models/interface/paged';
import { TopicListItem } from '../../../models/forum/forum.model';
import { ModuleListItem } from '../../../models/tutorial/tutorial.model';

describe('PublicProfileComponent (logic)', () => {
  let userService: jasmine.SpyObj<UserRequestService>;
  let topicService: jasmine.SpyObj<TopicService>;
  let moduleService: jasmine.SpyObj<ModuleService>;
  let paramMap: Subject<ParamMap>;

  function build(role: string = Roles.User): PublicProfileComponent {
    paramMap = new Subject();
    userService = jasmine.createSpyObj<UserRequestService>('UserRequestService', ['getPublicProfile']);
    userService.getPublicProfile.and.returnValue(of({ slug: 'bob', username: 'Bob', role } as unknown as PublicProfileModel));

    topicService = jasmine.createSpyObj<TopicService>('TopicService', ['list']);
    topicService.list.and.returnValue(of({ items: [{ slug: 't' }], total: 1 } as unknown as PagedResult<TopicListItem>));

    moduleService = jasmine.createSpyObj<ModuleService>('ModuleService', ['listByAuthor']);
    moduleService.listByAuthor.and.returnValue(of([{ slug: 'm' }] as unknown as ModuleListItem[]));

    TestBed.configureTestingModule({
      imports: [PublicProfileComponent],
      providers: [
        ...commonTestProviders(),
        { provide: UserRequestService, useValue: userService },
        { provide: TopicService, useValue: topicService },
        { provide: ModuleService, useValue: moduleService },
        { provide: ActivatedRoute, useValue: { paramMap: paramMap.asObservable() } },
      ],
    });

    return TestBed.createComponent(PublicProfileComponent).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('slug vide => notFound', () => {
    const c = build();
    c.ngOnInit();
    paramMap.next(convertToParamMap({}));
    expect(c.notFound()).toBeTrue();
    expect(c.loading()).toBeFalse();
  });

  it('charge le profil, les topics, pas de modules pour un simple USER', () => {
    const c = build(Roles.User);
    c.ngOnInit();
    paramMap.next(convertToParamMap({ slug: 'Bob' })); // lowercased
    expect(userService.getPublicProfile).toHaveBeenCalledWith('bob');
    expect(c.profile()?.username).toBe('Bob');
    expect(c.isModdeur()).toBeFalse();
    expect(c.topics().length).toBe(1);
    expect(c.topicsState()).toBe('ready');
    expect(moduleService.listByAuthor).not.toHaveBeenCalled();
  });

  it('og:image : logo du site sans photo uploadée, avatar sinon', () => {
    const c = build();
    const ogImage = () => document.head.querySelector('meta[property="og:image"]')?.getAttribute('content') ?? '';
    userService.getPublicProfile.and.returnValue(
      of({ slug: 'bob', role: Roles.User, pdpPath: 'public/assets/placeholder.png', hasAvatar: false } as unknown as PublicProfileModel),
    );
    c.ngOnInit();
    paramMap.next(convertToParamMap({ slug: 'bob' }));
    expect(ogImage()).not.toContain('placeholder.png');

    userService.getPublicProfile.and.returnValue(
      of({ slug: 'bob', role: Roles.User, pdpPath: 'uploads/users/2/avatar/2.webp', hasAvatar: true } as unknown as PublicProfileModel),
    );
    paramMap.next(convertToParamMap({ slug: 'bob' }));
    expect(ogImage()).toContain('/uploads/users/2/avatar/2.webp');
  });

  it('charge les modules pour un MODDEUR', () => {
    const c = build(Roles.Moddeur);
    c.ngOnInit();
    paramMap.next(convertToParamMap({ slug: 'bob' }));
    expect(c.isModdeur()).toBeTrue();
    expect(moduleService.listByAuthor).toHaveBeenCalledWith('bob');
    expect(c.modules().length).toBe(1);
    expect(c.modulesState()).toBe('ready');
  });

  it('profil introuvable (404) => notFound, pas privé', () => {
    const c = build();
    userService.getPublicProfile.and.returnValue(
      throwError(() => new HttpErrorResponse({ status: 404 })),
    );
    c.ngOnInit();
    paramMap.next(convertToParamMap({ slug: 'ghost' }));
    expect(c.notFound()).toBeTrue();
    expect(c.isPrivate()).toBeFalse();
    expect(c.profile()).toBeNull();
  });

  it('profil privé (403) => isPrivate, pas notFound', () => {
    const c = build();
    userService.getPublicProfile.and.returnValue(
      throwError(() => new HttpErrorResponse({ status: 403 })),
    );
    c.ngOnInit();
    paramMap.next(convertToParamMap({ slug: 'secret' }));
    expect(c.isPrivate()).toBeTrue();
    expect(c.notFound()).toBeFalse();
    expect(c.profile()).toBeNull();
  });

  it('erreur de chargement des topics => state error', () => {
    const c = build();
    topicService.list.and.returnValue(throwError(() => ({})));
    c.ngOnInit();
    paramMap.next(convertToParamMap({ slug: 'bob' }));
    expect(c.topicsState()).toBe('error');
  });

  it('erreur de chargement des modules => state error (modder)', () => {
    const c = build(Roles.Moddeur);
    moduleService.listByAuthor.and.returnValue(throwError(() => ({})));
    c.ngOnInit();
    paramMap.next(convertToParamMap({ slug: 'bob' }));
    expect(c.modulesState()).toBe('error');
  });
});
