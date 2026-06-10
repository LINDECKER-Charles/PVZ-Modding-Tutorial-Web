/** Nature d'une demande de contact (sérialisation snake_case côté back). */
export type ContactRequestType = 'problem' | 'feedback';

/** Cycle de vie d'une demande de contact côté admin. */
export type ContactRequestStatus = 'new' | 'processed';

/**
 * Corps du POST public /api/contact. `website` est le champ leurre (honeypot) :
 * masqué dans l'UI, il doit rester vide pour un humain ; toute valeur non vide
 * est ignorée silencieusement côté back. Cf. feature 21.
 */
export interface CreateContactPayload {
  type: ContactRequestType;
  email: string;
  subject: string;
  message: string;
  website: string;
}

/** Demande de contact, vue admin (GET /api/admin/contact). */
export interface ContactRequestItem {
  id: number;
  type: ContactRequestType;
  email: string;
  subject: string;
  message: string;
  userId: number | null;
  username: string | null;
  status: ContactRequestStatus;
  createdAt: string;
}
