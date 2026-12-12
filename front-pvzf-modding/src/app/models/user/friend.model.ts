export interface ServiceResult {
  success: boolean;
  message: string;
}

export interface UserPreview {
  id: number;
  slug: string;
  username?: string | null;
  pdpPath?: string | null;
  /** Photo de profil uploadée (sinon l'endpoint d'avatar répond 404 : initiale affichée sans requête). */
  hasAvatar?: boolean;
  supporterSince?: string | null;
  /** Rôle plateforme (USER, MODDER, ADMIN, SUPER_ADMIN). */
  role?: string;
}

export interface FriendRequestDto {
  requestSenderId: number;
  requestGetterId: number;
  createdAt: string;
  isAccepted: boolean | null;
  requestSender?: UserPreview;
  requestGetter?: UserPreview;
}
