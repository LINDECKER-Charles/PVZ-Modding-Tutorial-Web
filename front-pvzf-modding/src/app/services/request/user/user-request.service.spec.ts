import { TestBed } from '@angular/core/testing';

import { UserRequestService } from './user-request.service';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('UserRequestService', () => {
  let service: UserRequestService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(UserRequestService);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});
