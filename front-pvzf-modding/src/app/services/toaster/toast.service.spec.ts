import { TestBed } from '@angular/core/testing';

import { ToastService } from './toast.service';

describe('ToastService', () => {
  let service: ToastService;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(ToastService);
    jasmine.clock().install();
  });

  afterEach(() => jasmine.clock().uninstall());

  it('demarre avec une liste vide', () => {
    expect(service.toasts()).toEqual([]);
  });

  it('show empile un toast avec id incremental et link normalise', () => {
    service.show('success', 'a');
    service.show('error', 'b', 0, '/x');

    const list = service.toasts();
    expect(list.length).toBe(2);
    expect(list[0]).toEqual(jasmine.objectContaining({ id: 1, type: 'success', message: 'a', link: null }));
    expect(list[1]).toEqual(jasmine.objectContaining({ id: 2, type: 'error', message: 'b', link: '/x' }));
  });

  it('applique la duree par defaut (3000) et auto-dismiss', () => {
    service.show('info', 'm');
    expect(service.toasts()[0].duration).toBe(3000);

    jasmine.clock().tick(2999);
    expect(service.toasts().length).toBe(1);

    jasmine.clock().tick(1);
    expect(service.toasts().length).toBe(0);
  });

  it('duration <= 0 desactive l\'auto-dismiss', () => {
    service.show('warning', 'persist', 0);
    jasmine.clock().tick(10_000);
    expect(service.toasts().length).toBe(1);
  });

  it('les raccourcis delegent a show avec le bon type', () => {
    service.success('s');
    service.error('e');
    service.warning('w');
    service.info('i');

    expect(service.toasts().map((t) => t.type)).toEqual(['success', 'error', 'warning', 'info']);
  });

  it('dismiss retire le toast cible uniquement', () => {
    service.show('info', 'a', 0);
    service.show('info', 'b', 0);
    service.dismiss(1);
    expect(service.toasts().map((t) => t.id)).toEqual([2]);
  });

  it('dismiss d\'un id inconnu est un no-op', () => {
    service.show('info', 'a', 0);
    service.dismiss(999);
    expect(service.toasts().length).toBe(1);
  });

  it('clear vide la liste', () => {
    service.show('info', 'a', 0);
    service.show('info', 'b', 0);
    service.clear();
    expect(service.toasts()).toEqual([]);
  });
});
