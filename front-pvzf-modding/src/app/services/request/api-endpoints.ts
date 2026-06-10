/**
 * Catalogue centralisé des chemins d'API, RELATIFS à `AbstractRequestService.baseUrl`
 * (qui contient déjà `environment.apiUrl + "/api"`). Aucun préfixe `/api` ici.
 *
 * Source de vérité unique pour les 16 services de `services/request/**`. Les segments
 * dynamiques (id, slug, email...) sont exposés en fabriques typées ; l'encodage des
 * valeurs utilisateur (`encodeURIComponent`) reste à la charge de l'appelant, comme
 * dans les services actuels.
 *
 * NOTE : la migration des services vers ces constantes est prévue en Vague 2 ;
 * ce module est volontairement exhaustif et figé (`as const`) sans être encore consommé.
 */
export const API = {
  /** Authentification par cookie (consommé par `AuthService`, hors `AbstractRequestService`). */
  auth: {
    base: '/auth',
    login: '/auth/login',
    register: '/auth/register',
    refresh: '/auth/refresh',
    logout: '/auth/logout',
  },

  /** Compte courant + profils publics. */
  user: {
    base: '/user',
    cardFragment: '/user/cardFragment',
    pdp: '/user/pdp',
    isVerified: '/user/isVerified',
    slug: '/user/slug',
    visibility: '/user/visibility',
    language: '/user/language',
    sendVerify: '/user/send-verify',
    verify: '/user/verify',
    byEmail: (email: string) => `/user/${email}`,
    publicProfile: (slug: string) => `/user/public/${slug}`,
    publicProfilePdp: (slug: string) => `/user/public/${slug}/pdp`,
  },

  /** Réinitialisation/sécurité (endpoints publics SSR-safe pour la plupart). */
  security: {
    base: '/security',
    sendResetPassword: '/security/send-reset-password',
    resetPassword: '/security/reset-password',
    emailAvailability: '/security/email-availability',
  },

  /** Relations d'amitié. */
  friend: {
    base: '/friend',
    request: '/friend/request',
    accept: '/friend/accept',
    reject: '/friend/reject',
    friend: '/friend/friend',
    list: '/friend/list',
    requestsReceived: '/friend/requests/received',
    requestsSent: '/friend/requests/sent',
  },

  /** Forum — sujets, votes, modération de sujet. */
  topics: {
    base: '/topics',
    bySlug: (slug: string) => `/topics/${slug}`,
    byId: (id: number) => `/topics/${id}`,
    publish: (id: number) => `/topics/${id}/publish`,
    pin: (id: number) => `/topics/${id}/pin`,
    lock: (id: number) => `/topics/${id}/lock`,
    vote: (id: number) => `/topics/${id}/vote`,
    acceptAnswer: (id: number) => `/topics/${id}/accept-answer`,
    linkTranslation: (id: number) => `/topics/${id}/translations/link`,
    /** POST (auth) : bascule l'état « enregistré » (bookmark) du sujet. */
    save: (id: number) => `/topics/${id}/save`,
    /** POST (auth) : signale le sujet à la modération (motif obligatoire). */
    report: (id: number) => `/topics/${id}/report`,
    comments: (topicId: number) => `/topics/${topicId}/comments`,
  },

  /**
   * Modération — file unifiée des signalements (MODÉRATEUR+).
   * `list` : GET paginé (filtres `status`/`type`) -> PagedResult<ReportItem>.
   * `resolve`/`reject` : POST de traitement (note optionnelle), audité côté back.
   */
  adminReports: {
    base: '/admin/reports',
    list: '/admin/reports',
    resolve: (id: number) => `/admin/reports/${id}/resolve`,
    reject: (id: number) => `/admin/reports/${id}/reject`,
  },

  /**
   * Formulaire de contact (feature 21).
   * `submit` : POST public (RateLimit strict + honeypot côté back).
   * `adminContact` : back-office ADMIN+ (liste paginée + changement de statut).
   */
  contact: {
    submit: '/contact',
  },
  adminContact: {
    list: '/admin/contact',
    status: (id: number) => `/admin/contact/${id}/status`,
  },

  /** Forum — commentaires (mutations hors contexte topic). */
  comments: {
    byId: (id: number) => `/comments/${id}`,
    /** POST (auth) : signale le commentaire à la modération (motif obligatoire). */
    report: (id: number) => `/comments/${id}/report`,
  },

  /** Forum — catégories et tags. */
  forumCategories: {
    base: '/forum-categories',
    tags: '/forum-categories/tags',
    byId: (id: number) => `/forum-categories/${id}`,
  },

  /** Forum — réactions (toggle). */
  reactions: {
    base: '/reactions',
  },

  /** Forum — upload de médias (images de question/commentaire). */
  forumMedia: '/forum/media',

  /** Tutoriel — modules. */
  tutorialModules: {
    base: '/tutorial/modules',
    reorder: '/tutorial/modules/reorder',
    /** GET : modules publiés d'un auteur (toutes langues), pour le profil public. */
    byAuthor: (slug: string) => `/tutorial/modules/by-author/${slug}`,
    bySlug: (slug: string) => `/tutorial/modules/${slug}`,
    byId: (id: number) => `/tutorial/modules/${id}`,
    /** POST : crée une traduction par copie liée (clone Draft dans la langue cible, même TranslationGroupId). */
    translate: (id: number) => `/tutorial/modules/${id}/translate`,
    /** GET : variantes du groupe de traductions (brouillons inclus si auteur/MODDER). */
    translations: (slug: string) => `/tutorial/modules/${slug}/translations`,
    /** GET : modules candidats à lier comme traduction (par titre, langue cible, hors groupe). */
    searchForTranslation: '/tutorial/modules/search-for-translation',
    lessons: (moduleId: number) => `/tutorial/modules/${moduleId}/lessons`,
    lessonsReorder: (moduleId: number) => `/tutorial/modules/${moduleId}/lessons/reorder`,
    /** GET (blob zip) : export du module (option `withTranslations`). */
    export: (id: number) => `/tutorial/modules/${id}/export`,
    /** POST (multipart) : inspection d'une archive sans écriture. */
    importPreview: '/tutorial/modules/import/preview',
    /** POST (multipart) : import transactionnel d'une archive. */
    import: '/tutorial/modules/import',
  },

  /** Tutoriel — leçons, médias, versions. */
  tutorialLessons: {
    media: '/tutorial/media',
    bySlug: (slug: string) => `/tutorial/lessons/${slug}`,
    byId: (id: number) => `/tutorial/lessons/${id}`,
    /** GET : variantes du groupe de traductions de la leçon. */
    translations: (slug: string) => `/tutorial/lessons/${slug}/translations`,
    discussion: (id: number) => `/tutorial/lessons/${id}/discussion`,
    linkTranslation: (id: number) => `/tutorial/lessons/${id}/translations/link`,
    /** POST : duplique le mini-cours dans une langue cible (brouillon, blocs copiés, même groupe). */
    translate: (id: number) => `/tutorial/lessons/${id}/translations`,
    progress: (id: number) => `/tutorial/lessons/${id}/progress`,
    versions: (id: number) => `/tutorial/lessons/${id}/versions`,
    version: (id: number, versionNumber: number) =>
      `/tutorial/lessons/${id}/versions/${versionNumber}`,
    restoreVersion: (id: number, versionNumber: number) =>
      `/tutorial/lessons/${id}/versions/${versionNumber}/restore`,
  },

  /** Tutoriel — progression Argent/Or. */
  tutorialProgress: {
    base: '/tutorial/progress',
  },

  /** Modération MODDER+ (tableau de bord + actions de gel/masquage). */
  moderation: {
    base: '/moderation',
    dashboard: '/moderation/dashboard',
    freezeUser: (userId: number) => `/moderation/users/${userId}/freeze`,
    unfreezeUser: (userId: number) => `/moderation/users/${userId}/unfreeze`,
    hideTopic: (id: number) => `/moderation/topics/${id}/hide`,
    unhideTopic: (id: number) => `/moderation/topics/${id}/unhide`,
    hideComment: (id: number) => `/moderation/comments/${id}/hide`,
    unhideComment: (id: number) => `/moderation/comments/${id}/unhide`,
  },

  /** Back-office ADMIN. */
  admin: {
    base: '/admin',
    auditLogs: '/admin/audit-logs',
    moderation: '/admin/moderation',
    byEmail: (email: string) => `/admin/${email}`,
    role: (email: string) => `/admin/${email}/role`,
    pdp: (email: string) => `/admin/pdp/${email}`,
    userContent: (userId: number) => `/admin/users/${userId}/content`,
    /** GET (MODDER+) : messages privés envoyés par l'utilisateur, paginés. */
    userMessages: (userId: number) => `/admin/users/${userId}/messages`,
    /** GET (MODÉRATION) : conversations de l'utilisateur (interlocuteur + dernier message), paginées. */
    userConversations: (userId: number) => `/admin/users/${userId}/conversations`,
    /** GET (MODÉRATION) : messages d'une conversation (envoyés ET reçus), paginés. */
    conversationMessages: (userId: number, conversationId: number) =>
      `/admin/users/${userId}/conversations/${conversationId}/messages`,
    /** GET (MODDER+) : toutes les images uploadées par l'utilisateur, paginées. */
    userMedia: (userId: number) => `/admin/users/${userId}/media`,
    content: (type: string, id: number) => `/admin/content/${type}/${id}`,
    /** GET (blob zip) : export des logs système + audit, filtré par période. */
    logsDownload: '/admin/logs/download',
    /** Tableau de bord analytique (`admin/stats/*`) : agrégats consommés par overview/analytics. */
    statsOverview: '/admin/stats/overview',
    statsSignups: '/admin/stats/signups',
    statsContent: '/admin/stats/content',
    statsReports: '/admin/stats/reports',
    statsDistributions: '/admin/stats/distributions',
    statsTraffic: '/admin/stats/traffic',
    /** GET : statistiques d'occupation de wwwroot (mémoïsées). */
    storage: '/admin/storage',
    /** GET : images d'un dossier de stockage (miniatures + plein format), paginées. */
    storageImages: '/admin/storage/images',
    /** POST : force le recalcul des statistiques de stockage. */
    storageRecalculate: '/admin/storage/recalculate',
    /** GET : parcours paginé d'un répertoire de wwwroot (dossiers + fichiers). */
    storageBrowse: '/admin/storage/browse',
    /** GET (blob streaming) : flux d'un fichier de wwwroot (aperçu inline / téléchargement). */
    storageFile: '/admin/storage/file',
  },

  /** Dons / Stripe. */
  donation: {
    base: '/donation',
    checkout: '/donation/checkout',
    supporterStatus: '/donation/supporter-status',
    myDonations: '/donation/my-donations',
    portal: '/donation/portal',
  },

  /** Centre de notifications. */
  notifications: {
    base: '/notifications',
    unreadCount: '/notifications/unread-count',
    read: (id: number) => `/notifications/${id}/read`,
    readAll: '/notifications/read-all',
    /** DELETE sur la racine : purge toutes les notifications de l'appelant. */
    clearAll: '/notifications',
  },

  /** Messagerie privée 1-à-1. */
  messages: {
    base: '/messages',
    conversations: '/messages/conversations',
    unreadCount: '/messages/unread-count',
    conversation: (id: number) => `/messages/conversations/${id}`,
    read: (id: number) => `/messages/conversations/${id}/read`,
    /** POST multipart : envoi d'une photo dans une conversation. */
    images: (conversationId: number) => `/messages/${conversationId}/images`,
    /** POST (auth) : signale un message privé à la modération (motif obligatoire). */
    report: (id: number) => `/messages/${id}/report`,
  },

  /** Internationalisation. */
  i18n: {
    base: '/i18n',
    languages: '/i18n/languages',
    detect: '/i18n/detect',
  },

  /** Recherche unifiée. */
  search: {
    base: '/search',
  },
} as const;

export type ApiEndpoints = typeof API;
