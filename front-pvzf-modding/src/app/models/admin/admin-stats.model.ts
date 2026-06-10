/**
 * Modèles des statistiques du back-office admin (`api/admin/stats/*`).
 *
 * Alignés sur les DTOs backend (fiche 35) : JSON camelCase, `DateOnly` sérialisé
 * en chaîne ISO `"2026-06-09"` (champ `day`). Les libellés serveur non traduits
 * (rôles `user|moddeur|admin`, statuts `active|frozen|banned`, langues = code BCP-47)
 * sont mappés côté front vers des clés i18n (`admin.charts.*`).
 */

/** Vue d'ensemble : compteurs + ratios de la plateforme (`GET admin/stats/overview`). */
export interface AdminOverviewStats {
  totalUsers: number;
  newUsers7d: number;
  verified: number;
  verifiedPct: number;
  banned: number;
  bannedPct: number;
  frozen: number;
  staff: number;
  moddeurs: number;
  onlineNow: number;
  topics: number;
  comments: number;
  reportsOpen: number;
  storageMo: number;
}

/** Comptage journalier d'une série simple (ex. inscriptions). `day` = date ISO. */
export interface DailyCount {
  day: string;
  value: number;
}

/** Point quotidien de production de contenu (topics + commentaires). */
export interface ContentPoint {
  day: string;
  topics: number;
  comments: number;
}

/** Point quotidien des signalements (ouverts vs résolus). */
export interface ReportsPoint {
  day: string;
  open: number;
  resolved: number;
}

/** Part d'une distribution (rôle, statut ou langue). `label` = code serveur brut. */
export interface DistributionSlice {
  label: string;
  value: number;
}

/** Distributions de population : rôles, statuts, langues. */
export interface AdminDistributions {
  roles: DistributionSlice[];
  statuses: DistributionSlice[];
  languages: DistributionSlice[];
}

/** Volume de requêtes par méthode HTTP. */
export interface MethodCount {
  method: string;
  count: number;
}

/** Endpoint le plus sollicité (méthode + chemin + nombre de hits). */
export interface EndpointHit {
  method: string;
  path: string;
  hits: number;
}

/** Trafic API : répartition par méthode + top endpoints (`GET admin/stats/traffic`). */
export interface AdminTraffic {
  methods: MethodCount[];
  topEndpoints: EndpointHit[];
}
