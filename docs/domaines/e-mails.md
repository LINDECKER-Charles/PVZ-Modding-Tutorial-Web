[Documentation](../README.md) › E-mails transactionnels

# E-mails transactionnels

*Public : développeurs back et opérateurs. Lecture : ~10 min.*

---

Le back envoie trois familles d'e-mails (vérification de compte, réinitialisation de mot de passe, notification de contact) par SMTP via MailKit, depuis une file de tâches en arrière-plan. Le canal est **toujours chiffré** et l'envoi **ne lève jamais** : un échec est journalisé et ne casse pas la requête.

## Sommaire

- [Événements et destinataires](#événements-et-destinataires)
- [Architecture d'envoi](#architecture-denvoi)
- [Gabarits, rendu et i18n](#gabarits-rendu-et-i18n)
- [Configuration SMTP](#configuration-smtp)
- [Expéditeur et Reply-To](#expéditeur-et-reply-to)
- [Comportement sans SMTP](#comportement-sans-smtp)
- [Sécurité de la composition](#sécurité-de-la-composition)
- [Journalisation et diagnostic](#journalisation-et-diagnostic)
- [Délivrabilité (DNS)](#délivrabilité-dns)
- [Tester en local](#tester-en-local)
- [Limites connues](#limites-connues)

## Événements et destinataires

| Événement | Déclencheur | Destinataire | Langue | Jeton / validité | Limite de débit |
|---|---|---|---|---|---|
| Vérification de compte | `POST /api/user/send-verify` (authentifié) | Adresse du compte | `PreferredLanguage` du compte, repli `en` | Jeton à usage unique, **30 min**, haché SHA-256 en base | 3 / heure |
| Réinitialisation de mot de passe | `POST /api/security/send-reset-password`, corps `{ email }` (anonyme) | Adresse du compte si elle existe | `PreferredLanguage`, repli `en` | Jeton à usage unique, **15 min**, haché SHA-256 | 3 / heure |
| Notification de contact | `POST /api/contact` (anonyme ou connecté) | Adresses de `Contact:AdminEmails` | Français fixe (e-mail interne) | Aucun | 5 / heure |

Précisions :

- **Un seul jeton actif par utilisateur** : une nouvelle demande supprime le jeton précédent avant d'en créer un autre. Seul le hash est stocké ; le jeton en clair ne vit que dans le lien du message.
- **Liens** : `{App:BaseUrl}/{lang}/verify#token=...` et `{App:BaseUrl}/{lang}/reset#token=...` (routes front `:lang/verify` et `:lang/reset`). Le jeton est dans le fragment, que le navigateur n'envoie jamais au serveur : il n'apparaît ni dans les journaux (nginx, edge, API) ni dans l'en-tête `Referer`. Le front le transmet ensuite dans le corps (`POST /api/user/verify` `{ token }`, `POST /api/security/reset-password`). Les pages lisent encore `?token=` pour les liens envoyés avant ce changement.
- **Réinitialisation** : réponse constante `200` que le compte existe ou non (anti-énumération) ; rien n'est mis en file si le compte est inconnu. Les consommer (`POST /api/security/reset-password`) invalide aussi toute session active.
- **Vérification** : la page front `check-email` déclenche l'envoi à son ouverture. Un compte déjà vérifié reçoit `400`.
- **Changement d'adresse** : il n'existe pas de gabarit dédié. La mise à jour du profil avec un nouvel e-mail normalise l'adresse et remet `IsVerified` à `false` ; le message de vérification (ci-dessus) est à redéclencher par `send-verify`.
- **Contact** : la demande est d'abord persistée (visible dans le panneau admin), puis notifiée en best-effort. Honeypot (`Website` rempli) : succès simulé, rien persisté ni envoyé. Bornes : sujet 3 à 150, message 10 à 4000 caractères, e-mail 255 au plus.

## Architecture d'envoi

```mermaid
sequenceDiagram
    participant U as "Client"
    participant S as "Service applicatif"
    participant Q as "BackgroundTaskQueue"
    participant W as "QueuedHostedService"
    participant F as "EmailFormateur"
    participant B as "EmailMessageBuilder"
    participant M as "EmailSender (MailKit)"
    participant SMTP as "Serveur SMTP"
    U->>S: "demande (verify, reset, contact)"
    S->>Q: "Enqueue(travail)"
    S-->>U: "200 immédiat"
    W->>Q: "dépile"
    W->>S: "nouveau scope DI : jeton, gabarit"
    S->>F: "sujet + corps HTML localisés"
    S->>M: "SendEmailAsync(OutgoingEmail)"
    M->>M: "IsConfigured ? config valide ?"
    M->>B: "Build(settings, email)"
    B-->>M: "MimeMessage (texte + HTML)"
    M->>SMTP: "connexion TLS, AUTH, DATA (timeout global)"
    SMTP-->>M: "250"
    M-->>W: "true / false (jamais d'exception)"
```

Éléments (`back-pvzf-modding/Infrastructure/Services/External/Email/`) :

| Classe | Rôle |
|---|---|
| `IMailSender` / `EmailSender` | Envoi SMTP MailKit, enregistré en `Scoped`. Retourne `false` sur tout échec ; ne lève qu'en cas d'annulation demandée |
| `OutgoingEmail` | `To`, `Subject`, `HtmlBody`, `ReplyTo?`, `TextBody?` ; l'expéditeur n'en fait pas partie. `OutgoingEmail.For(to, content, replyTo)` part d'un `EmailContent` |
| `EmailSettings` | Options de la section `EmailSettings`, valeurs dérivées et validation |
| `EmailMessageBuilder` | Composition MIME et validation stricte des adresses |
| `EmailFormateur` | Assemble chaque e-mail (vérification, reset, notification de contact) : textes, lien, image, validité |
| `Templates/EmailLayout` | Gabarit HTML unique dans la DA du site + partie texte, produits depuis le même modèle |
| `Templates/EmailCopy` | Catalogue des textes des e-mails de compte, une entrée par langue du site |
| `Templates/EmailView` | Modèle de vue du gabarit ; `EmailAssets` liste les images hébergées |
| `EmailPlainText` | Repli : partie texte dérivée du HTML quand l'e-mail n'en fournit pas (les liens gardent leur URL) |

La file (`BackgroundTaskQueue` + `QueuedHostedService`, voir [backend](../architecture/backend.md)) garde la latence SMTP hors du chemin de requête. Chaque tâche ouvre **son propre scope DI** (elle survit à la requête) ; une tâche en échec est journalisée sans arrêter le worker. Producteurs : `UserAccountService` (vérification), `SecurityService` (reset), `ContactService` (contact).

## Gabarits, rendu et i18n

Les trois e-mails partagent un gabarit, `EmailLayout`, qui reprend la DA PvZ Fusion du site : bandeau bois avec le logo et le mot-symbole « Fusion Docs », bandeau ciel avec pastille, titre en Luckiest Guy et mascotte, liseré de pelouse en damier, feuille d'almanach crème, bouton « graine » doré, pied de page bois. La palette est recopiée de `front-pvzf-modding/src/styles/tokens.css` (les clients de messagerie ignorent les variables CSS).

| E-mail | Mascotte | Contenu |
|---|---|---|
| Vérification | `mascotte-protips` | Salutation par pseudo, bouton, pastille de validité, lien de secours en clair, encadré « vous n'avez pas créé de compte ? » |
| Reset | `mascotte-thinking` | Idem, plus la déconnexion des autres sessions ; encadré « vous n'êtes pas à l'origine de cette demande ? » |
| Contact (équipe) | `mascotte-warning` (problème) ou `mascotte-protips` (retour) | Tableau type / e-mail / date / sujet, message cité, bouton vers `/{lang}/admin/contact` |

- **Langues** : les 8 langues du site (`en`, `fr`, `es`, `ja`, `ko`, `uk`, `vi`, `zh-Hans`) pour la vérification et le reset, dans `EmailCopy`. La langue est `User.PreferredLanguage` normalisée par `SupportedLanguages.Canonical()` ; toute valeur inconnue retombe sur `en`. Le slogan et la mention de copyright du pied de page reprennent `footer.tagline` et `footer.copyright` des catalogues du front. Voir [i18n](i18n.md) : ajouter une langue impose d'ajouter son entrée à `EmailCopy` (un test le vérifie).
- **Sujet** : `{App:Name} - {sujet localisé}` ; un texte d'aperçu (*preheader*) masqué le complète dans la boîte de réception.
- **Validité affichée** : lue dans `VerificationToken.Lifetime` (30 min) et `ResetToken.Lifetime` (15 min), qui fixent aussi l'expiration en base.
- **Encodage** : le modèle (`EmailView`) ne contient que du texte brut ; le gabarit passe tout ce qu'il insère (pseudo, adresse, URL, saisie du visiteur) par `WebUtility.HtmlEncode`. Les sauts de ligne du message de contact deviennent `<br/>` après encodage.
- **Partie texte** : produite par `EmailLayout` depuis le même modèle (titre, paragraphes, libellé du bouton puis URL en clair, validité, pied de page), jamais dérivée du HTML ; le message final est `multipart/alternative`. `EmailPlainText.FromHtml` ne sert plus que de repli pour un `OutgoingEmail` sans `TextBody`.
- **Notification de contact** : en français uniquement (équipe).

### Rendu dans les clients de messagerie

| Technique | Pourquoi |
|---|---|
| Mise en page en tableaux `role="presentation"`, styles en ligne, largeur fluide bornée à 600 px | Seul socle commun à Gmail, Outlook, Apple Mail et Thunderbird |
| Fond et encre posés ensemble sur chaque cellule | Un mode sombre forcé ne peut pas inverser l'un sans l'autre |
| Relief « autocollant » par bordures pleines (contour 3 px, bas épaissi), bouton en cellule de tableau | `box-shadow` et images de bouton ne sont pas fiables ; le bouton reste cliquable images bloquées |
| Dégradés, coins arrondis, `@media (max-width: 620px)` et `@media (prefers-color-scheme: dark)` | Améliorations seulement : sans elles, le message reste lisible et complet |
| Polices du site en `@font-face` (sous-ensembles latin), replis `Arial Black` / `Segoe UI` / `Trebuchet MS` | Gmail et Outlook ignorent les polices web ; ja, ko, zh-Hans et uk passent par les replis système |
| Images décoratives (`alt=""`) avec dimensions explicites, mot-symbole en texte | Le message garde sa structure quand le client bloque les images distantes |

### Images et polices hébergées

Les images sont servies par le front : `{App:BaseUrl}/assets/email/*.png` (`front-pvzf-modding/public/assets/email/`), des PNG à palette générés depuis les sprites `assets/pvzf/` à deux fois leur taille d'affichage (3 à 31 Ko). Le dossier `email` est exclu de `npm run assets:images` : les clients de messagerie ne lisent ni WebP ni AVIF.

- **Contrat permanent** : un e-mail délivré référence ces URL à vie. Un fichier de `assets/email/` ne se renomme ni ne se supprime ; une nouvelle version prend un nouveau nom. Un test back vérifie que chaque image d'`EmailAssets` existe dans le front.
- **Polices** : `@font-face` pointe sur `{App:BaseUrl}/assets/fonts/*.woff2`. Le serveur SSR les sert avec `Access-Control-Allow-Origin: *` (`font-cors-policy.ts`), sans quoi les clients qui chargent les polices web (Apple Mail, iOS) les refusent comme ressource d'une autre origine.
- **`App:BaseUrl` non absolu** (vide, relatif) : aucune image ni police n'est référencée, le message reste complet en texte.
- **`Message-Id`** : généré sur le domaine de l'expéditeur plutôt que sur le nom d'hôte du conteneur.

## Configuration SMTP

Section `EmailSettings` (`EmailSettings__*` en conteneur, variables `SMTP_*` du stack ; table exhaustive dans [variables d'environnement](../demarrage/variables-environnement.md)).

| Clé | Variable stack | Défaut | Rôle |
|---|---|---|---|
| `Host` | `SMTP_HOST` | vide | Serveur SMTP. **Vide = envois désactivés** |
| `Port` | `SMTP_PORT` | `465` | Port |
| `UseSSL` | `SMTP_USE_SSL` | `true` | `true` : TLS implicite sur 465, STARTTLS obligatoire sur tout autre port. `false` : STARTTLS obligatoire |
| `Username` | `SMTP_USERNAME` | vide | Adresse complète de la boîte (authentification) |
| `Password` | `SMTP_PASSWORD` | vide | Mot de passe de la boîte (secret) |
| `FromName` | `SMTP_FROM_NAME` | `App:Name` | Nom affiché |
| `FromAddress` | `SMTP_FROM_ADDRESS` | `Username` | Adresse expéditrice |
| `TimeoutSeconds` | (non exposée par compose) | `30` | Borne d'un envoi complet (connexion, authentification, DATA), 5 à 300 |
| `Contact:AdminEmails` | `CONTACT_ADMIN_EMAIL` | vide | Destinataire de la notification de contact (une seule adresse via compose, index 0) |

Hostinger (staging et production) : `SMTP_HOST=smtp.hostinger.com`, `SMTP_PORT=465`, `SMTP_USE_SSL=true`. Le port 465 est préféré au 587 : réglage recommandé par l'hébergeur, et le TLS implicite (RFC 8314) chiffre la session avant tout échange, sans fenêtre de déclassement STARTTLS. Repli si 465 est filtré : `SMTP_PORT=587` et `SMTP_USE_SSL=false` (STARTTLS obligatoire). `SMTP_FROM_NAME` vaut `PVZF-Modding` en production et `Test PVZF-Modding` en staging. Les secrets vivent dans le coffre (voir [DEVOPS-SECRETS](../DEVOPS-SECRETS.md)).

**Politique TLS** (`EmailSettings.SocketOptions` + garde dans `EmailSender`) :

| `UseSSL` | Port | Mode |
|---|---|---|
| `true` | 465 | TLS implicite (`SslOnConnect`) |
| `true` | autre | STARTTLS obligatoire |
| `false` | autre que 465 | STARTTLS obligatoire |
| `false` | 465 | **Configuration invalide** (envoi refusé, erreur journalisée) |

Aucun mode ne retombe en clair : après connexion, un canal non sécurisé (`!client.IsSecure`) lève avant toute authentification.

**Validation** (`GetConfigurationErrors`, évaluée à chaque envoi si `Host` est renseigné) : `Username` et `Password` non vides, port entre 1 et 65535, `UseSSL=true` sur 465, `TimeoutSeconds` entre 5 et 300, `FromAddress` boîte valide. Les messages d'erreur ne contiennent aucune valeur de configuration.

**Délai** : `TimeoutSeconds` borne l'ensemble de l'opération (jeton lié à celui de la file) et le timeout socket MailKit ; un dépassement journalise une erreur et retourne `false`. **Aucune nouvelle tentative** : un échec après DATA peut avoir été délivré, un renvoi dupliquerait le message.

## Expéditeur et Reply-To

- L'expéditeur est **imposé par la configuration**, jamais par l'appelant : `From = FromName <FromAddress>`, avec repli `FromAddress = Username` et `FromName = App:Name` (les variables compose absentes arrivent en chaîne vide, d'où un test `IsNullOrWhiteSpace`).
- **`FromAddress` doit appartenir à la boîte authentifiée** (ou à l'un de ses alias). Les messageries mutualisées comme Hostinger refusent ou déclassent un `From` étranger, ce qui casse aussi l'alignement SPF/DKIM exigé par DMARC. En production, laisser `SMTP_FROM_ADDRESS` vide.
- Une adresse tierce n'est possible qu'en **`Reply-To`** : le formulaire de contact y place l'adresse du visiteur, jamais en `From`. Si l'adresse saisie n'est pas une boîte nue valide (par exemple `Nom <a@b>`), elle est omise du `Reply-To` (avertissement journalisé) et la notification part quand même.

## Comportement sans SMTP

`SMTP_HOST` vide est un cas normal (local, E2E), jamais une erreur de démarrage : chaque envoi journalise un avertissement `SMTP non configuré (EmailSettings:Host vide) : e-mail « <sujet> » non envoyé.` et retourne `false`. Les parcours applicatifs répondent comme si le message était parti (la file masque le résultat). De même, sans `Contact:AdminEmails`, la demande de contact est persistée et la notification est ignorée avec un avertissement.

## Sécurité de la composition

`EmailMessageBuilder` :

- **Adresses** (`To`, `ReplyTo`, `FromAddress`) : une **seule boîte nue**, parseur MimeKit en mode `Strict` ; rejet des noms affichés, formes `<...>`, routes, groupes, listes, adresses sans domaine et de tout caractère de contrôle ou de fin de ligne (y compris U+2028 et U+2029).
- **Domaines punycode** (`xn--...`) acceptés : la validation est structurelle, sans comparer l'adresse analysée à la saisie (MimeKit décode le punycode ; la comparaison de chaînes refusait à tort une adresse légitime).
- **En-têtes** : `Subject` et nom d'expéditeur aplatis (`SanitizeHeaderText`) contre l'injection CR/LF.
- **Corps** : contenu utilisateur HTML-encodé dans les gabarits.

## Journalisation et diagnostic

| Niveau | Message (résumé) | Cause probable |
|---|---|---|
| Information | `E-mail {MessageId} envoyé à {Recipient}.` | Succès |
| Avertissement | `SMTP non configuré ... e-mail « sujet » non envoyé` | `SMTP_HOST` vide |
| Erreur | `Configuration SMTP invalide, e-mail non envoyé : ...` | Erreur de validation (liste ci-dessus) |
| Erreur | `E-mail rejeté avant envoi : ...` | Adresse invalide (destinataire, Reply-To, From) |
| Erreur | `Envoi SMTP vers ... abandonné : délai de N s dépassé (hôte:port)` | Réseau filtré, hôte injoignable, `TimeoutSeconds` trop court |
| Erreur | `Échec de l'envoi SMTP vers ... (hôte:port)` + exception | Authentification refusée, From refusé, TLS, erreur serveur |
| Erreur | `Contact notification for request #N failed ...` | Notification de contact non partie (la demande reste visible en admin) |

Les identifiants ne sont jamais journalisés (pas de journal de protocole : il contiendrait l'AUTH encodé). L'adresse du destinataire figure en revanche dans les journaux applicatifs ; à traiter comme donnée personnelle dans la politique de rétention.

Piste d'audit : `VERIFY_EMAIL_SENT`, `RESET_PASSWORD_EMAIL_SENT`, `CONTACT_REQUEST_CREATED` (voir [backend](../architecture/backend.md)).

## Délivrabilité (DNS)

Pour le domaine d'expédition de la boîte Hostinger, quatre enregistrements conditionnent la réception :

| Enregistrement | Valeur attendue |
|---|---|
| MX | `mx1.hostinger.com` (5), `mx2.hostinger.com` (10) |
| SPF | `v=spf1 include:_spf.mail.hostinger.com ~all` |
| DKIM | sélecteur de signature `hostingermail1` (TXT), `hostingermail-a` (CNAME) |
| DMARC | `v=DMARC1; p=none` aujourd'hui, sans `rua` |

Un envoi réel vérifié par le formulaire de contact montre une soumission authentifiée en TLS 1.3 et `spf=pass`, `dkim=pass`, `dmarc=pass`. Reste à faire côté DNS : ajouter une adresse de rapports (`rua=`) au DMARC, observer quelques semaines, passer à `p=quarantine`, puis durcir le SPF en `-all` une fois confirmé que seul Hostinger émet pour le domaine.

## Tester en local

1. **Sans SMTP** (défaut de `.env.example`, `SMTP_HOST` vide) : tout fonctionne, aucun message ne part. Suivre les avertissements `SMTP non configuré` dans les journaux du conteneur API (`docker compose logs -f` sur le service API). Les comptes E2E sont semés déjà vérifiés (`DevelopmentSeeder`), la vérification d'e-mail n'est donc pas nécessaire pour les parcours.
2. **Avec un vrai SMTP** : charger en plus les clés du coffre, comme indiqué dans `.env.example` :

   ```bash
   docker compose --env-file .env --env-file .env.staging up -d
   ```

   Renseigner `CONTACT_ADMIN_EMAIL` pour recevoir la notification de contact ; le test le plus simple est de soumettre le formulaire de contact avec une adresse de test (boîte vers elle-même), puis de contrôler les en-têtes reçus (`Authentication-Results`).
3. **Hors compose** : la section `EmailSettings` de `appsettings.template.json` documente les clés ; ne jamais committer le fichier réel.
4. **Attrape-mails local** : le TLS étant obligatoire (canal non chiffré refusé avant AUTH), un serveur SMTP de test en clair n'est pas utilisable ; il faudrait un serveur proposant STARTTLS avec un certificat accepté par le conteneur.
5. **Tests automatisés** : le formatage (`EmailFormateur`), la composition (`EmailMessageBuilder`, `EmailPlainText`) et la configuration (`EmailSettings`) sont testés unitairement sans SMTP ; `EmailSender` (I/O réseau) est exclu de la couverture. Voir [tests](../qualite/tests.md).

## Limites connues

- **Pas de nouvelle tentative ni de file persistante** : la file est en mémoire ; un redémarrage de l'API perd les messages en attente, et un échec SMTP n'est visible que dans les journaux.
- **Succès apparent** : `send-verify` répond `200` et l'audit `VERIFY_EMAIL_SENT` / `RESET_PASSWORD_EMAIL_SENT` est écrit à la mise en file, avant le résultat réel de l'envoi.
- **Contact** : une seule adresse destinataire via compose (`Contact__AdminEmails__0`) ; plusieurs adresses nécessitent la configuration hors compose.
- **Pas d'e-mail de changement d'adresse ni de bienvenue** : voir plus haut.
- **Notification de contact non localisée** (français fixe).
- **Rendu par client** : le gabarit est vérifié dans Chromium (clair, sombre, mobile, images bloquées) ; un envoi réel vers Gmail, Outlook et Apple Mail reste le seul contrôle de rendu exact.

---

Pages liées : [Backend](../architecture/backend.md) · [Sécurité](../architecture/securite.md) · [Configuration](../demarrage/configuration.md) · [Variables d'environnement](../demarrage/variables-environnement.md) · [Secrets (DevOps)](../DEVOPS-SECRETS.md) · [Internationalisation](i18n.md) · [Déploiement](../exploitation/deploiement.md)
