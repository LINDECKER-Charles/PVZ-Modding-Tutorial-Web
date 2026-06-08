import { TestBed } from '@angular/core/testing';

import { FriendRequestService } from './friend-request';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('FriendRequestService', () => {
  let service: FriendRequestService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(FriendRequestService);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});
