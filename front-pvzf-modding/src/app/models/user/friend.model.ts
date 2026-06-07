export interface ServiceResult {
  success: boolean;
  message: string;
}

export interface UserPreview {
  id: number;
  slug: string;
  username?: string | null;
  pdpPath?: string | null;
  supporterSince?: string | null;
}

export interface FriendRequestDto {
  requestSenderId: number;
  requestGetterId: number;
  createdAt: string;
  isAccepted: boolean | null;
  requestSender?: UserPreview;
  requestGetter?: UserPreview;
}
