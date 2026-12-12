import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { of, throwError } from 'rxjs';

import { AdminContact } from './admin-contact';
import { ContactService } from '../../../services/request/support/contact.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { ContactRequestItem } from '../../../models/support/contact.model';
import { PagedResult } from '../../../models/interface/paged';
import { ServiceResult } from '../../../models/user/friend.model';
import { pageHeadingIssues } from '../../../../testing/page-heading';

function makeRequest(over: Partial<ContactRequestItem> = {}): ContactRequestItem {
  return {
    id: 1,
    type: 'problem',
    email: 'visitor@test.local',
    subject: 'Sujet',
    message: 'Message complet de la demande.',
    userId: null,
    username: null,
    status: 'new',
    createdAt: '2026-01-01T00:00:00Z',
    ...over,
  };
}

describe('AdminContact (logic)', () => {
  let contact: jasmine.SpyObj<ContactService>;
  let toaster: jasmine.SpyObj<ToastService>;

  function build(browser = true): AdminContact {
    contact = jasmine.createSpyObj<ContactService>('ContactService', ['getRequests', 'setStatus']);
    contact.getRequests.and.returnValue(of({ items: [makeRequest()], total: 1 } as unknown as PagedResult<ContactRequestItem>));
    contact.setStatus.and.returnValue(of({} as ServiceResult));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);

    TestBed.configureTestingModule({
      imports: [AdminContact],
      providers: [
        ...commonTestProviders(),
        { provide: ContactService, useValue: contact },
        { provide: ToastService, useValue: toaster },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
      ],
    });

    return TestBed.createComponent(AdminContact).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== init =====

  it('SSR : aucune requête', () => {
    const c = build(false);
    c.ngOnInit();
    expect(contact.getRequests).not.toHaveBeenCalled();
  });

  it('charge la file avec le statut new par défaut', () => {
    const c = build();
    c.ngOnInit();
    expect(contact.getRequests).toHaveBeenCalledWith(1, 20, undefined, 'new');
    expect(c.requests().length).toBe(1);
    expect(c.total()).toBe(1);
    expect(c.loading()).toBeFalse();
  });

  it('gère l erreur de chargement', () => {
    const c = build();
    contact.getRequests.and.returnValue(throwError(() => ({})));
    c.ngOnInit();
    expect(c.error()).toBeTruthy();
  });

  // ===== filtres / pagination =====

  it('setTypeFilter et setStatusFilter rechargent en page 1 (« all » => undefined)', () => {
    const c = build();
    c.ngOnInit();
    c.page.set(3);
    c.setTypeFilter('feedback');
    expect(c.page()).toBe(1);
    expect(contact.getRequests).toHaveBeenCalledWith(1, 20, 'feedback', 'new');

    c.setStatusFilter('all');
    expect(contact.getRequests).toHaveBeenCalledWith(1, 20, 'feedback', undefined);
  });

  it('goToPage borne la navigation', () => {
    const c = build();
    contact.getRequests.and.returnValue(of({ items: [makeRequest()], total: 60 } as unknown as PagedResult<ContactRequestItem>));
    c.ngOnInit();
    contact.getRequests.calls.reset();

    c.goToPage(0);
    c.goToPage(99);
    expect(contact.getRequests).not.toHaveBeenCalled();

    c.goToPage(2);
    expect(c.page()).toBe(2);
    expect(contact.getRequests).toHaveBeenCalled();
  });

  // ===== détail =====

  it('toggleDetail déplie puis replie le message', () => {
    const c = build();
    const request = makeRequest({ id: 5 });
    c.toggleDetail(request);
    expect(c.expandedId()).toBe(5);
    c.toggleDetail(request);
    expect(c.expandedId()).toBeNull();
  });

  // ===== changement de statut =====

  it('toggleStatus marque une demande new comme processed et recharge', async () => {
    const c = build();
    c.ngOnInit();
    contact.getRequests.calls.reset();

    await c.toggleStatus(makeRequest({ id: 7, status: 'new' }));

    expect(contact.setStatus).toHaveBeenCalledWith(7, 'processed');
    expect(toaster.success).toHaveBeenCalled();
    expect(contact.getRequests).toHaveBeenCalled();
    expect(c.processingId()).toBeNull();
  });

  it('toggleStatus rouvre une demande processed', async () => {
    const c = build();
    c.ngOnInit();

    await c.toggleStatus(makeRequest({ id: 7, status: 'processed' }));

    expect(contact.setStatus).toHaveBeenCalledWith(7, 'new');
  });

  it('toggleStatus signale une erreur sans bloquer le verrou', async () => {
    const c = build();
    c.ngOnInit();
    contact.setStatus.and.returnValue(throwError(() => ({ error: { message: 'nope' } })));

    await c.toggleStatus(makeRequest({ id: 7 }));

    expect(toaster.error).toHaveBeenCalledWith('nope');
    expect(c.processingId()).toBeNull();
  });

  it('recule d une page quand la dernière ligne d une page > 1 est traitée', async () => {
    const c = build();
    c.ngOnInit();
    c.page.set(2);

    await c.toggleStatus(makeRequest());

    expect(c.page()).toBe(1);
  });

  it('rend un h1 unique, cible du aria-labelledby du main', () => {
    build();
    const fixture = TestBed.createComponent(AdminContact);
    fixture.detectChanges();
    expect(pageHeadingIssues(fixture.nativeElement as HTMLElement)).toEqual([]);
  });
});
