import { TestBed } from '@angular/core/testing';

import { AdminRequest } from './admin-request';

describe('Admin', () => {
  let service: AdminRequest;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(AdminRequest);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});
