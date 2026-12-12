import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { PaginationComponent } from './pagination';

describe('PaginationComponent', () => {
  let fixture: ComponentFixture<PaginationComponent>;
  let component: PaginationComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PaginationComponent, TranslateModule.forRoot()],
    }).compileComponents();

    fixture = TestBed.createComponent(PaginationComponent);
    component = fixture.componentInstance;
  });

  /** Configure les inputs requis puis déclenche un cycle de détection. */
  function setup(inputs: {
    page: number;
    pageSize?: number;
    total?: number;
    siblings?: number;
  }): void {
    fixture.componentRef.setInput('page', inputs.page);
    if (inputs.pageSize !== undefined) {
      fixture.componentRef.setInput('pageSize', inputs.pageSize);
    }
    if (inputs.total !== undefined) {
      fixture.componentRef.setInput('total', inputs.total);
    }
    if (inputs.siblings !== undefined) {
      fixture.componentRef.setInput('siblings', inputs.siblings);
    }
    fixture.detectChanges();
  }

  function numberedButtons(): HTMLButtonElement[] {
    return Array.from(
      fixture.nativeElement.querySelectorAll('.pg-btn:not(.pg-edge)'),
    ) as HTMLButtonElement[];
  }

  function edgeButtons(): HTMLButtonElement[] {
    return Array.from(
      fixture.nativeElement.querySelectorAll('.pg-btn.pg-edge'),
    ) as HTMLButtonElement[];
  }

  it('crée le composant', () => {
    setup({ page: 1, total: 0 });
    expect(component).toBeTruthy();
  });

  it('calcule totalPages et borne current dans [1, totalPages]', () => {
    setup({ page: 99, total: 100, pageSize: 20 });
    expect(component.totalPages()).toBe(5);
    expect(component.current()).toBe(5);

    setup({ page: 0, total: 100, pageSize: 20 });
    expect(component.current()).toBe(1);
  });

  it('calcule rangeFrom et rangeTo, y compris dernière page partielle et total nul', () => {
    setup({ page: 2, pageSize: 20, total: 100 });
    expect(component.rangeFrom()).toBe(21);
    expect(component.rangeTo()).toBe(40);

    setup({ page: 5, pageSize: 20, total: 95 });
    expect(component.rangeTo()).toBe(95);

    setup({ page: 1, pageSize: 20, total: 0 });
    expect(component.rangeFrom()).toBe(0);
  });

  it('insère des ellipses dans tokens et conserve les bornes 1 et N', () => {
    setup({ page: 5, pageSize: 20, total: 200, siblings: 1 });
    const tokens = component.tokens();

    expect(component.totalPages()).toBe(10);
    expect(tokens.some((t) => t === null)).toBe(true);
    expect(tokens).toContain(1);
    expect(tokens).toContain(10);
    expect(tokens[0]).toBe(1);
    expect(tokens[tokens.length - 1]).toBe(10);
  });

  it('reflète canPrev/canNext et désactive les boutons edge correspondants', () => {
    setup({ page: 1, total: 100, pageSize: 20 });
    expect(component.canPrev()).toBe(false);
    expect(component.canNext()).toBe(true);

    let edges = edgeButtons();
    expect(edges[0].disabled).toBe(true);
    expect(edges[edges.length - 1].disabled).toBe(false);

    setup({ page: 5, total: 100, pageSize: 20 });
    expect(component.canNext()).toBe(false);

    edges = edgeButtons();
    expect(edges[edges.length - 1].disabled).toBe(true);
  });

  it('émet pageChange avec la valeur cible au clic sur un bouton numéroté', () => {
    setup({ page: 1, total: 100, pageSize: 20 });

    let emitted: number | undefined;
    component.pageChange.subscribe((v) => (emitted = v));

    // total=100/pageSize=20 → 5 pages, jetons « 1 2 … 5 ». La page 2 est visible et
    // diffère de la page courante (1).
    const target = numberedButtons().find(
      (b) => b.textContent?.trim() === '2',
    );
    expect(target).toBeDefined();
    target!.click();

    expect(emitted).toBe(2);
  });

  it("n'émet pas pageChange au clic sur la page courante", () => {
    setup({ page: 1, total: 100, pageSize: 20 });

    let emitted = false;
    component.pageChange.subscribe(() => (emitted = true));

    const active = fixture.nativeElement.querySelector(
      '.pg-btn.is-active',
    ) as HTMLButtonElement;
    expect(active).toBeTruthy();
    active.click();

    expect(emitted).toBe(false);
  });

  it("affiche .pager-info seulement si total > 0", () => {
    setup({ page: 1, total: 0 });
    expect(fixture.nativeElement.querySelector('.pager-info')).toBeNull();

    setup({ page: 1, total: 100, pageSize: 20 });
    expect(fixture.nativeElement.querySelector('.pager-info')).not.toBeNull();
  });

  it('marque le bouton actif avec aria-current="page"', () => {
    setup({ page: 3, total: 100, pageSize: 20 });

    const active = fixture.nativeElement.querySelector(
      '.pg-btn.is-active',
    ) as HTMLButtonElement;
    expect(active).toBeTruthy();
    expect(active.getAttribute('aria-current')).toBe('page');
  });
});

describe('PaginationComponent (mode liens : pagination crawlable)', () => {
  let fixture: ComponentFixture<PaginationComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PaginationComponent, TranslateModule.forRoot()],
      providers: [provideRouter([])],
    }).compileComponents();

    fixture = TestBed.createComponent(PaginationComponent);
    fixture.componentRef.setInput('pageParam', 'page');
  });

  function render(page: number): HTMLElement {
    fixture.componentRef.setInput('page', page);
    fixture.componentRef.setInput('pageSize', 20);
    fixture.componentRef.setInput('total', 100);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('rend de vrais liens (href) au lieu de boutons, page 1 sans paramètre', () => {
    const el = render(3);
    expect(el.querySelector('button')).toBeNull();

    const hrefs = Array.from(el.querySelectorAll('a.pg-btn:not(.pg-edge)')).map((a) =>
      a.getAttribute('href'),
    );
    expect(hrefs[0]).toBe('/');
    expect(hrefs).toContain('/?page=2');
    expect(hrefs).toContain('/?page=5');
  });

  it('liens précédent/suivant annotés rel=prev/next', () => {
    const el = render(3);
    expect(el.querySelector('a[rel="prev"]')?.getAttribute('href')).toBe('/?page=2');
    expect(el.querySelector('a[rel="next"]')?.getAttribute('href')).toBe('/?page=4');
  });

  it('bord inactif rendu sans lien, marqué aria-disabled', () => {
    const el = render(1);
    expect(el.querySelector('a[rel="prev"]')).toBeNull();
    expect(el.querySelector('.pg-edge.is-disabled')?.getAttribute('aria-disabled')).toBe('true');
  });
});
