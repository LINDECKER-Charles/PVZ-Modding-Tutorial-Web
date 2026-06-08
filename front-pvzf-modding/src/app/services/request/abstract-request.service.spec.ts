import { TestBed } from '@angular/core/testing';

import { AbstractRequestService } from './abstract-request.service';
import { commonTestProviders } from '../../../testing/test-setup';

describe('AbstractRequestService', () => {
  let service: AbstractRequestService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(AbstractRequestService);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});
