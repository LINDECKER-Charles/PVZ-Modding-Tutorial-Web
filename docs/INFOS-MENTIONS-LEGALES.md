# Informations à compléter — pages légales

Les pages légales (mentions légales `/:lang/mentions-legales`, politique de confidentialité `/:lang/confidentialite`, CGU `/:lang/cgu`) sont rédigées avec des **placeholders en MAJUSCULES entre crochets**, identiques dans les 8 catalogues i18n (`front-pvzf-modding/public/assets/i18n/*.json`).

Remplir le champ « → » de chaque ligne ci-dessous.

## Commun aux trois pages

| Placeholder | Attendu | Valeur                           |
|---|---|----------------------------------|
| `[DERNIERE_MAJ_DATE]` | Date de dernière mise à jour des pages (format lisible, ex. `12 juin 2026`) | 10 juin 2026                     |
| `[CONTACT_EMAIL]` | Adresse email de contact publique (questions, signalements, exercice des droits RGPD) | →   charles.lindecker@outlook.fr |

## Mentions légales

| Placeholder | Attendu | Valeur                           |
|---|---|----------------------------------|
| `[EDITEUR_NOM]` | Nom de l'éditeur du site (personne physique ou morale) | Charles LINDECKER                |
| `[EDITEUR_STATUT]` | Statut juridique (ex. « particulier », « association loi 1901 », « SASU au capital de … ») | Auto Entreprise                  |
| `[EDITEUR_ADRESSE]` | Adresse postale de l'éditeur (domicile ou siège social) | 9 rue Lothaire Nancy             |
| `[DIRECTEUR_PUBLICATION]` | Nom du directeur de la publication (souvent l'éditeur lui-même) | Charles LINDECKER                |
| `[HEBERGEUR_NOM]` | Raison sociale de l'hébergeur | Hostinger                        |
| `[HEBERGEUR_ADRESSE]` | Adresse postale de l'hébergeur | Aucune idée cherche sur internet |
| `[HEBERGEUR_SITE]` | Site web (ou téléphone) de l'hébergeur | www.hostinger.com                               |

## Politique de confidentialité

| Placeholder | Attendu | Valeur                       |
|---|---|------------------------------|
| `[DPO_CONTACT]` | Contact du référent protection des données (nom et/ou email ; peut être identique à `[CONTACT_EMAIL]`) | charles.lindecker@outlook.fr |
| `[DUREE_CONSERVATION_LOGS]` | Durée de conservation des journaux de sécurité/audit contenant IP et user agent (ex. « 12 mois ») — à aligner avec la rotation réelle des logs back | 12 Mois                      |

Rappels (déjà rédigés dans la page, à vérifier après mise en prod) :
- La page affirme qu'**aucun cookie non essentiel** n'est utilisé (pas de bannière de consentement). Si un outil d'analytics ou tout traceur tiers est ajouté un jour, il faudra implémenter une bannière de consentement **avant** son activation et mettre à jour la section cookies.
- Les sous-traitants déclarés sont l'hébergeur et Stripe (paiement des dons). Tout nouveau sous-traitant (CDN, emailing…) doit être ajouté à la section « Destinataires ».

## CGU

| Placeholder | Attendu | Valeur                         |
|---|---|--------------------------------|
| `[DROIT_PAYS]` | Droit applicable (ex. « la France ») | France ou Europeen si possible |


## Procédure de substitution

Une fois ce document rempli :

1. Substituer chaque placeholder dans les **8 catalogues i18n** (`en`, `es`, `fr`, `ja`, `ko`, `uk`, `vi`, `zh-Hans`) — les placeholders sont strictement identiques dans toutes les langues, un rechercher/remplacer global sur `front-pvzf-modding/public/assets/i18n/` suffit (ex. `grep -rl "\[EDITEUR_NOM\]" | xargs sed -i 's/\[EDITEUR_NOM\]/…/g'`).
2. Vérifier qu'il ne reste aucun placeholder : `grep -rn "\[\(EDITEUR\|HEBERGEUR\|CONTACT\|DPO\|DUREE\|DROIT\|TRIBUNAL\|DIRECTEUR\|DERNIERE\)" front-pvzf-modding/public/assets/i18n/`.
3. Faire valider le contenu final par une personne compétente en droit (le gabarit fourni n'est pas un avis juridique).
