/** Type de contenu modérable d'un utilisateur. */
export type UserContentType = 'topic' | 'comment';

/** Élément de contenu (topic ou commentaire) produit par un utilisateur. */
export interface UserContentItem {
  type: UserContentType;
  id: number;
  title?: string | null;
  excerpt: string;
  createdAt: string;
  isDeleted: boolean;
  /** Slug du topic parent (lien de consultation ; absent pour les commentaires orphelins). */
  topicSlug?: string | null;
}

/** Page de contenu utilisateur (GET /api/admin/users/{userId}/content), plus récent d'abord. */
export interface UserContentPage {
  items: UserContentItem[];
  total: number;
}
