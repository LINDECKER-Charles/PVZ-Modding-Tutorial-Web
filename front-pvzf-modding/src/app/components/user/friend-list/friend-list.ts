import {ChangeDetectionStrategy, Component, computed, inject, OnInit, signal} from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { FriendRequestService } from '../../../services/request/user/friend-request';
import { MessagingService } from '../../../services/request/user/messaging.service';
import { FriendRequestDto, ServiceResult, UserPreview } from '../../../models/user/friend.model';
import {ToastService} from '../../../services/toaster/toast.service';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { RevealDirective } from '../../../directives/reveal.directive';
import { ValidationService } from '../../../services/utils/validation.service';
import { Router, RouterLink } from '@angular/router';
import { LanguageService } from '../../../services/core/language';
import { SupporterBadgeComponent } from '../../shared/supporter-badge/supporter-badge.component';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { AvatarComponent } from '../../shared/avatar/avatar.component';
import { apiErrorMessage } from '../../../core/api-error';


@Component({
  selector: 'app-friend-list',
  standalone: true,
  imports: [RevealDirective, RouterLink, SupporterBadgeComponent, TranslateModule, LocLinkPipe, AvatarComponent],
  templateUrl: './friend-list.html',
  styleUrl: './friend-list.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FriendList implements OnInit {

  private friendRequestService = inject(FriendRequestService);
  private messagingService = inject(MessagingService);
  private toaster = inject(ToastService);
  private validation = inject(ValidationService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);

  public friends = signal<UserPreview[]>([]);
  public receivedRequests = signal<FriendRequestDto[]>([]);
  public sentRequests = signal<FriendRequestDto[]>([]);

  public loading = signal<boolean>(false);
  public sendingRequest = signal<boolean>(false);

  public friendSlug = signal<string>('');

  async ngOnInit(): Promise<void> {
    await this.loadAll();
  }

  public async loadAll(): Promise<void> {
    this.loading.set(true);

    try {
      const [friends, received, sent] = await Promise.all([
        firstValueFrom(this.friendRequestService.getFriends()),
        firstValueFrom(this.friendRequestService.getReceivedRequests()),
        firstValueFrom(this.friendRequestService.getSentRequests()),
      ]);

      this.friends.set(friends);
      this.receivedRequests.set(received);
      this.sentRequests.set(sent);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('social.friends.errorLoad'));
    } finally {
      this.loading.set(false);
    }
  }

  public onFriendSlugInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.friendSlug.set(input.value.trim().toLowerCase());
  }

  public async sendRequest(): Promise<void> {
    const slug = this.friendSlug().trim().toLowerCase();

    if (!slug) {
      this.toaster.error(this.translate.instant('social.friends.errorSlugRequired'));
      return;
    }

    if (!this.validation.validSlug(slug)) {
      this.toaster.error(this.translate.instant('social.friends.errorSlugInvalid'));
      return;
    }

    this.sendingRequest.set(true);

    try {
      const result: ServiceResult = await firstValueFrom(
        this.friendRequestService.sendRequest(slug)
      );

      this.toaster.success(result.message);
      this.friendSlug.set('');
      await this.loadAll();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('social.friends.errorSendRequest'));
    } finally {
      this.sendingRequest.set(false);
    }
  }

  public async acceptRequest(slug: string): Promise<void> {
    await this.executeAction(() => this.friendRequestService.acceptRequest(slug));
  }

  public async rejectRequest(slug: string): Promise<void> {
    await this.executeAction(() => this.friendRequestService.rejectRequest(slug));
  }

  public async cancelRequest(slug: string): Promise<void> {
    await this.executeAction(() => this.friendRequestService.cancelRequest(slug));
  }

  public async removeFriend(slug: string): Promise<void> {
    await this.executeAction(() => this.friendRequestService.removeFriend(slug));
  }

  /** Ouvre (ou crée) la conversation avec un ami puis navigue vers le fil. */
  public async messageFriend(friend: UserPreview): Promise<void> {
    try {
      const conversation = await firstValueFrom(
        this.messagingService.getOrCreateConversation(friend.id),
      );
      void this.router.navigate(['/', this.language.current(), 'messages', conversation.id]);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('messaging.errorOpen'));
    }
  }

  private async executeAction(action: () => Observable<ServiceResult>): Promise<void> {
    try {
      const result: ServiceResult = await firstValueFrom(action());
      this.toaster.success(result.message);
      await this.loadAll();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('social.friends.errorGeneric'));
    }
  }

  public getSenderSlug(request: FriendRequestDto): string {
    return request.requestSender?.slug ?? '';
  }

  public getGetterSlug(request: FriendRequestDto): string {
    return request.requestGetter?.slug ?? '';
  }

  public getDisplayName(user?: UserPreview): string {
    if (!user) return this.translate.instant('social.friends.unknownUser');
    return user.username?.trim() || user.slug;
  }

  public pendingReceivedRequests = computed(() =>
    this.receivedRequests().filter(request => request.isAccepted === null)
  );

  public pendingSentRequests = computed(() =>
    this.sentRequests().filter(request => request.isAccepted === null)
  );

  public pendingReceivedCount = computed(() =>
    this.pendingReceivedRequests().length
  );

  public pendingSentCount = computed(() =>
    this.pendingSentRequests().length
  );
}
