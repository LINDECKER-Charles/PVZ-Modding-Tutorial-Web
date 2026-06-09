import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { ToastContainerComponent } from './toast-container.component';
import { ToastService } from './toast.service';
import { LanguageService } from '../core/language';
import { ToastItem } from '../../models/interface/toast.model';

describe('ToastContainerComponent', () => {
  let fixture: ComponentFixture<ToastContainerComponent>;
  let component: ToastContainerComponent;
  let toast: jasmine.SpyObj<Pick<ToastService, 'dismiss'>> & { toasts: () => ToastItem[] };

  const item = (p: Partial<ToastItem>): ToastItem => ({
    id: 1,
    type: 'info',
    message: 'msg',
    duration: 3000,
    link: null,
    ...p,
  });

  beforeEach(async () => {
    toast = jasmine.createSpyObj<ToastService>('ToastService', ['dismiss']) as never;
    (toast as any).toasts = signal<ToastItem[]>([]);

    await TestBed.configureTestingModule({
      imports: [ToastContainerComponent],
      providers: [
        provideRouter([]),
        { provide: ToastService, useValue: toast },
        { provide: LanguageService, useValue: { current: signal('fr') } as unknown as LanguageService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ToastContainerComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('dismiss délègue au service', () => {
    component.dismiss(7);
    expect(toast.dismiss).toHaveBeenCalledWith(7);
  });

  it('handleClick : sans lien ne fait rien', async () => {
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigateByUrl').and.resolveTo(true);
    await component.handleClick(item({ link: null }));
    expect(toast.dismiss).not.toHaveBeenCalled();
    expect(nav).not.toHaveBeenCalled();
  });

  it('handleClick : lien interne -> dismiss + navigation localisée', async () => {
    const router = TestBed.inject(Router);
    const navByUrl = spyOn(router, 'navigateByUrl').and.resolveTo(true);
    const navigate = spyOn(router, 'navigate').and.resolveTo(true);
    await component.handleClick(item({ id: 3, link: '/forum/5' }));
    expect(toast.dismiss).toHaveBeenCalledWith(3);
    expect(navByUrl.calls.any() || navigate.calls.any()).toBeTrue();
  });
});
