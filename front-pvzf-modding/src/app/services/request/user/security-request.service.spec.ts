import { TestBed } from '@angular/core/testing';

import { SecurityRequestService } from './security-request.service';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('SecurityRequestService', () => {
  let service: SecurityRequestService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(SecurityRequestService);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});
