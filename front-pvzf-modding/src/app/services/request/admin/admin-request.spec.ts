import { TestBed } from '@angular/core/testing';

import { AdminRequest } from './admin-request';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('Admin', () => {
  let service: AdminRequest;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(AdminRequest);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});
