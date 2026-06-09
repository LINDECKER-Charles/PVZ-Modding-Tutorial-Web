export const Roles = {
  User: 'USER',
  Banned: 'BANNED',
  Moddeur: 'MODDEUR',
  Moderateur: 'MODERATEUR',
  Admin: 'ADMIN',
  SuperAdmin: 'SUPER_ADMIN',
} as const;

export type Role = typeof Roles[keyof typeof Roles];

const RANK: Record<string, number> = {
  [Roles.SuperAdmin]: 5,
  [Roles.Admin]: 4,
  [Roles.Moderateur]: 3,
  [Roles.Moddeur]: 2,
  [Roles.User]: 1,
  [Roles.Banned]: 0,
};

export function rank(role: string | null | undefined): number {
  return role && role in RANK ? RANK[role] : 1;
}

/** Contribution de contenu (tutoriels) : rang ≥ MODDEUR. */
export function isModdeurRole(role: string | null | undefined): boolean {
  return rank(role) >= rank(Roles.Moddeur);
}

/** Modération (masquage, gel, signalements) : rang ≥ MODERATEUR. */
export function isModeratorRole(role: string | null | undefined): boolean {
  return rank(role) >= rank(Roles.Moderateur);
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
