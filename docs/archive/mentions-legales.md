# Informations — pages légales

> **État : substitution appliquée le 10 juin 2026 dans les 8 catalogues i18n** (`en`, `es`, `fr`, `ja`, `ko`, `uk`, `vi`, `zh-Hans`). Plus aucun placeholder restant (grep vérifié, JSON valides). Les tableaux ci-dessous reflètent les valeurs réellement en production dans les catalogues.

Les pages légales (mentions légales `/:lang/mentions-legales`, politique de confidentialité `/:lang/confidentialite`, CGU `/:lang/cgu`) étaient rédigées avec des **placeholders en MAJUSCULES entre crochets**, identiques dans les 8 catalogues i18n (`front-pvzf-modding/public/assets/i18n/*.json`).

## Commun aux trois pages

| Placeholder | Attendu | Valeur appliquée |
|---|---|---|
| `[DERNIERE_MAJ_DATE]` | Date de dernière mise à jour des pages | 10 juin 2026 — localisée par langue (`June 10, 2026`, `2026年6月10日`, `10 de junio de 2026`, etc.) |
| `[CONTACT_EMAIL]` | Adresse email de contact publique (questions, signalements, exercice des droits RGPD) | charles.lindecker@outlook.fr |

## Mentions légales

| Placeholder | Attendu | Valeur appliquée |
|---|---|---|
| `[EDITEUR_NOM]` | Nom de l'éditeur du site (personne physique ou morale) | Charles LINDECKER |
| `[EDITEUR_STATUT]` | Statut juridique | entrepreneur individuel (micro-entreprise) — traduit par langue avec le terme français entre parenthèses (ex. en : « sole proprietor (French micro-entreprise) ») |
| `[EDITEUR_ADRESSE]` | Adresse postale de l'éditeur (domicile ou siège social) | 9 rue Lothaire, 54000 Nancy, France |
| `[DIRECTEUR_PUBLICATION]` | Nom du directeur de la publication (souvent l'éditeur lui-même) | Charles LINDECKER |
| `[HEBERGEUR_NOM]` | Raison sociale de l'hébergeur | Hostinger International Ltd (entité contractante pour les clients UE selon les Terms of Service et le DPA officiels de hostinger.com) |
| `[HEBERGEUR_ADRESSE]` | Adresse postale de l'hébergeur | 61 Lordou Vironos str., 6023 Larnaca, Cyprus (source : hostinger.com/legal/universal-terms-of-service-agreement et hostinger.com/legal/dpa) |
| `[HEBERGEUR_SITE]` | Site web (ou téléphone) de l'hébergeur | https://www.hostinger.com |

## Politique de confidentialité

| Placeholder | Attendu | Valeur appliquée |
|---|---|---|
| `[DPO_CONTACT]` | Contact du référent protection des données (nom et/ou email ; peut être identique à `[CONTACT_EMAIL]`) | charles.lindecker@outlook.fr |
| `[DUREE_CONSERVATION_LOGS]` | Durée de conservation des journaux de sécurité/audit contenant IP et user agent — à aligner avec la rotation réelle des logs back | 12 mois — localisée par langue (`12 months`, `12个月`, `12 meses`, etc.) |

Rappels (déjà rédigés dans la page, à vérifier après mise en prod) :
- La page affirme qu'**aucun cookie non essentiel** n'est utilisé (pas de bannière de consentement). Si un outil d'analytics ou tout traceur tiers est ajouté un jour, il faudra implémenter une bannière de consentement **avant** son activation et mettre à jour la section cookies.
- Les sous-traitants déclarés sont l'hébergeur et Stripe (paiement des dons). Tout nouveau sous-traitant (CDN, emailing…) doit être ajouté à la section « Destinataires ».

## CGU

| Placeholder | Attendu | Valeur appliquée |
|---|---|---|
| `[DROIT_PAYS]` | Droit applicable | Le droit français, complété par la réglementation de l'Union européenne applicable (notamment le RGPD) — la demande « France ou Européen si possible » a été interprétée ainsi, phrase localisée par langue |
| `[TRIBUNAL_COMPETENT]` | Juridiction compétente | Les tribunaux de Nancy (France) — localisé par langue ; la phrase hôte ne contenait pas de réserve consommateurs, aucune n'a été ajoutée |

## Substitution (effectuée le 10 juin 2026)

1. Chaque placeholder a été substitué dans les **8 catalogues i18n** (`en`, `es`, `fr`, `ja`, `ko`, `uk`, `vi`, `zh-Hans`) : valeurs neutres identiques partout (noms, email, adresses, URL), valeurs localisées par langue (date, statut juridique, durée des logs, droit applicable, juridiction).
2. Vérification effectuée : `grep -rn "\[\(EDITEUR\|HEBERGEUR\|CONTACT\|DPO\|DUREE\|DROIT\|TRIBUNAL\|DIRECTEUR\|DERNIERE\)" front-pvzf-modding/public/assets/i18n/` → zéro résultat ; les 8 JSON restent valides (JSON.parse OK).
3. Reste à faire : faire valider le contenu final par une personne compétente en droit (le gabarit fourni n'est pas un avis juridique).
