# SmartLunch — Système de gestion des repas scolaires multi-écoles

Collège LaSalle Montréal  
Techniques de l'informatique — Programmation (420.BP)  
Développement d'applications Web Serveur II (420-DW4-AS)  
Enseignante : Salima Hassaine  

---

## Présentation du projet

**SmartLunch** est une application Web transactionnelle multi-écoles développée avec **ASP.NET Core (.NET 10)**, **Entity Framework Core**, **ASP.NET Core Identity** et **SQLite**.

Elle couvre les **875 écoles primaires publiques et privées du Grand Montréal** (données officielles du Ministère de l'Éducation du Québec — Données Québec) et permet :
- aux **parents** de se rattacher à leur école primaire, d'inscrire leurs enfants (classe, préférences, allergies), de commander les repas quotidiens et de recharger leurs crédits (Stripe, PayPal, validation DEV) ;
- aux **directeurs / administrateurs d'école** de planifier les menus, suivre les commandes du jour et déclencher des fermetures d'urgence **strictement pour leur propre école** ;
- au **SuperAdmin** d'ajouter et de gérer les écoles du réseau ainsi que de superviser l'ensemble des établissements.

---

## Comptes de démonstration

La base de données initialise automatiquement les comptes suivants (déjà vérifiés par courriel) :

| Rôle | Courriel | Mot de passe | École / Portée |
| :--- | :--- | :--- | :--- |
| **SuperAdmin** | `superadmin@smartlunch.com` | `SuperAdmin123!` | Réseau complet : ajout et gestion des 875 écoles primaires du Grand Montréal |
| **Directeur (École 1)** | `admin@smartlunch.com` | `Admin123!` | École Saint-Jean-Baptiste-de-la-Salle (Montréal) — planification, commandes et comptes de son école |
| **Directeur (École 2)** | `admin2@smartlunch.com` | `Admin123!` | École Sainte-Catherine-Labouré (Montréal) — environnement isolé de l'école 1 |
| **Parent** | `parent@smartlunch.com` | `Parent123!` | École Saint-Jean-Baptiste-de-la-Salle — 2 enfants (Emma `E-31`, Lucas `E-42`), solde de `25,00 $` |

---

## Fonctionnalités

### 1. Multi-écoles & Répertoire du Grand Montréal
- **875 écoles primaires préchargées** (`SmartLunch/Data/greater-montreal-primary-schools.json`) :
  - **745 écoles publiques** réparties sur les 14 centres de services scolaires et commissions scolaires du Grand Montréal (Montréal, Laval, Rive-Sud et Rive-Nord).
  - **130 écoles privées** offrant l'enseignement primaire dans le Grand Montréal.
- **Sélection d'école à l'inscription** : recherche instantanée (insensible aux accents) par nom d'école, ville, rue, code postal ou centre de services scolaire pour les parents et les directeurs.
- **Espace SuperAdmin (`/AdminSchools`)** : ajout de nouvelles écoles, modification, activation/désactivation, statistiques par établissement et accès rapide à la planification ou aux comptes de chaque école.
- **Isolation stricte par école** : chaque administrateur d'école ne voit et ne modifie que les menus, les commandes, les fermetures d'urgence et les comptes de son propre établissement.

### 2. Espace Parent
- Inscription avec rattachement à l'école primaire et gestion des profils d'enfants (classe, préférences alimentaires, allergies).
- Calendrier mensuel par enfant affichant les 3 choix de repas planifiés par son école.
- Indicateurs de repas populaires, favoris par enfant et détection automatique des allergènes.
- Commandes en lot avec option de portion généreuse (`+1,50 $`) et déduction automatique des crédits disponibles.
- Annulation permise jusqu'à `08 h 30` le jour même avec remboursement automatique en crédits.
- **Recharge de crédits (`/Orders/Credits`)** :
  - Montants prédéfinis (`10 $`, `25 $`, `50 $`, `100 $`) ou montant personnalisé (`1,00 $` à `500,00 $`).
  - Choix de la méthode de paiement : **Stripe** ou **PayPal**.
  - Page de confirmation (`/Orders/CreditCheckout/{id}`), suivi des commandes en attente et **bouton `[DEV]`** permettant de valider immédiatement une recharge en développement avec protection contre la double validation.

### 3. Espace Directeur d'école & Administration
- Gestion du catalogue des repas (nom, description, prix, allergènes, popularité).
- Planification mensuelle et quotidienne des menus (exactement 3 choix distincts par journée ouverte ou journée pédagogique/fermée) isolée par école.
- Rapport quotidien des commandes et synthèse des portions pour la cuisine.
- Fermeture exceptionnelle (ex. tempête de neige) clôturant la journée uniquement pour l'école concernée et remboursant automatiquement les parents en crédits.

### 4. Sécurité, Hachage & Vérification par courriel
- **Hachage explicite des mots de passe (`SmartLunchPasswordHasher`)** : implémentation de `IPasswordHasher<ApplicationUser>` basée sur **PBKDF2-HMAC-SHA512** (`210 000` itérations, sel cryptographique aléatoire de `128` bits, clé dérivée de `256` bits, comparaison en temps constant) avec mise à niveau transparente des anciens hachages Identity à la connexion.
- **Vérification de courriel via Resend (SDK officiel `.NET`)** :
  - Envoi de courriels transactionnels HTML et texte brut lors de l'inscription (`/Account/Register`, `/Account/ConfirmEmail`, `/Account/ResendEmailConfirmation`).
  - Clé d'idempotence par tentative et reprises automatiques avec backoff sur erreurs réseau, `5xx` et `429`.
  - Blocage de la connexion tant que l'adresse courriel n'est pas confirmée, avec lien de renvoi.
  - Mode de secours **DEV** intégré lorsqu'aucune clé API Resend n'est configurée localement.

---

## Démarrage et configuration locale

### Lancer l'application
```bash
dotnet run --project SmartLunch
```
La base de données SQLite (`SmartLunch/smartlunch.db`) est créée ou mise à niveau automatiquement au démarrage (tables, colonnes `SchoolId` et 875 écoles primaires du Grand Montréal).

### Configurer Resend (envoi réel des courriels de vérification)
Ne jamais enregistrer la clé API dans `appsettings.json` ni dans Git. Utilisez **User Secrets** ou une variable d'environnement :

```bash
dotnet user-secrets init --project SmartLunch
dotnet user-secrets set "Email:ApiKey" "re_votre_cle_envoi" --project SmartLunch
```

Ou via variable d'environnement (`RESEND_API_KEY` ou `RESEND_APITOKEN`).  
Tant que `Email:From` utilise l'expéditeur de test `SmartLunch <onboarding@resend.dev>`, testez l'inscription avec l'adresse courriel de votre compte Resend (ou configurez un domaine vérifié dans Resend puis mettez à jour `Email:From` dans `SmartLunch/appsettings.json`).

### Paramètres de paiement (`SmartLunch/appsettings.json`)
La section `Payments` permet d'activer ou désactiver la validation de développement (`EnableDevValidation`) et de renseigner ultérieurement vos clés `Stripe` et `PayPal`.

### Déploiement Docker (Azure Container Apps, Render, Railway)
Un `Dockerfile` multi-étapes (.NET 10) est inclus à la racine du dépôt :
```bash
docker build -t smartlunch .
docker run -p 8080:8080 -v smartlunch_data:/data \
  -e RESEND_API_KEY="re_votre_cle_envoi" \
  -e Email__From="SmartLunch <noreply@votre-domaine.com>" \
  -e Email__EnableDevFallback="false" \
  smartlunch
```
Sur **Render**, **Railway** ou **Azure Container Apps**, connectez ce dépôt GitHub (branche `main`), configurez les variables d'environnement ci-dessus et montez optionnellement un volume persistant sur `/data` pour conserver `smartlunch.db` entre les redéploiements.

