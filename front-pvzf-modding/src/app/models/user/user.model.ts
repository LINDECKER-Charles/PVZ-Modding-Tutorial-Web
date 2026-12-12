export interface UserModel {
  id?: number,
  username: string,
  email: string,
  slug: string,
  isPublic: boolean,
  role: string,
  isVerified: boolean,
  cardDust: number,
  cardFragment: number,
  slugChangedAt?: string | null,
  supporterSince?: string | null,
  /** Photo de profil uploadée (sinon `GET /user/pdp` répond 404). */
  hasAvatar?: boolean,
  /** Motif de gel (renseigné lorsque le compte est gelé / rôle BANNED). */
  frozenReason?: string | null,
  /** Date de gel ISO (si disponible). */
  frozenAt?: string | null,
  /** Rôle restauré au dégel (si disponible). */
  previousRole?: string | null
}

export interface PublicProfileModel {
  slug: string,
  username?: string | null,
  pdpPath?: string | null,
  /** Photo de profil uploadée (sinon l'endpoint d'avatar répond 404). */
  hasAvatar?: boolean,
  createdAt: string,
  supporterSince?: string | null,
  reputation?: number,
  /** Rôle sanitisé côté back : 'MODDER' ou 'USER' (admins jamais révélés). */
  role: string
}
export interface giftAvailable {
  message: string,
  available: boolean,
  nextGift?: Date,
  remainingHour?: number,
  remainingMinute?: number,
  remainingSecond?: number
}

export interface claimGift {
  cardDust: number,
  cardFragment: number,
  addedCardDust : number,
  addedCardFragment : number,
  nextGift: Date
}

export interface uncraftPreview {
  common: number,
  rare: number,
  epic : number,
  ultimate : number,
  cardFragment: number
}
