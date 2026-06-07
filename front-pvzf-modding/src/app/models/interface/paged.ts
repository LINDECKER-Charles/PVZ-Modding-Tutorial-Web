export interface PagedResult<T> {
  items: T[];
  total: number;
  limit: number;
  offset: number;
}

export interface AdminUsersFilters {
  search?: string;
  role?: string;
  verified?: boolean | null;
}
