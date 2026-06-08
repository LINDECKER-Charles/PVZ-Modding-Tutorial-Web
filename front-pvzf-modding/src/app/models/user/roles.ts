export const Roles = {
  User: 'USER',
  Banned: 'BANNED',
  Modder: 'MODDER',
  Admin: 'ADMIN',
  SuperAdmin: 'SUPER_ADMIN',
} as const;

export type Role = typeof Roles[keyof typeof Roles];

const RANK: Record<string, number> = {
  [Roles.SuperAdmin]: 4,
  [Roles.Admin]: 3,
  [Roles.Modder]: 2,
  [Roles.User]: 1,
  [Roles.Banned]: 0,
};

export function rank(role: string | null | undefined): number {
  return role && role in RANK ? RANK[role] : 1;
}

export function isModderRole(role: string | null | undefined): boolean {
  return rank(role) >= rank(Roles.Modder);
}

export function isAdminRole(role: string | null | undefined): boolean {
  return rank(role) >= rank(Roles.Admin);
}

export function isSuperAdmin(role: string | null | undefined): boolean {
  return role === Roles.SuperAdmin;
}

/**
 * Mirrors the back-end rule: an actor may only perform privileged actions
 * (delete, ban, role change) on a target whose rank is strictly lower.
 */
export function canActOn(actorRole: string | null | undefined, targetRole: string | null | undefined): boolean {
  return rank(actorRole) > rank(targetRole);
}
