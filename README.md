# SmartLunch

Application web de gestion de repas scolaires développée en ASP.NET Core (.NET 10), Entity Framework Core et SQLite.

Projet réalisé au Collège LaSalle (420-DW4-AS).

## Fonctionnalités

- Multi-écoles avec les écoles primaires du Grand Montréal (données publiques du MEQ)
- Gestion des rôles : SuperAdmin (gestion des écoles), Directeur d'école (planification et commandes de son école) et Parent
- Inscription avec choix de l'école primaire et vérification de l'adresse courriel via Resend
- Gestion des enfants, classes, préférences alimentaires et alertes d'allergies
- Calendrier mensuel de commande (3 choix de repas par jour, portion supplémentaire, favoris, annulation avant 08 h 30)
- Recharge de crédits (Stripe, PayPal et mode DEV) et historique des transactions
- Hachage des mots de passe avec PBKDF2-HMAC-SHA512

## Démarrage local

```bash
dotnet run --project SmartLunch
```

La base SQLite (`SmartLunch/smartlunch.db`) est créée automatiquement au démarrage.

### Configuration Resend (courriels)

Configurer la clé API localement avec User Secrets ou la variable d'environnement `RESEND_API_KEY` :

```bash
dotnet user-secrets init --project SmartLunch
dotnet user-secrets set "Email:ApiKey" "re_..." --project SmartLunch
```

Mettre à jour `Email:From` dans `SmartLunch/appsettings.json` (ou via `Email__From`) avec une adresse d'un domaine vérifié sur Resend.

## Déploiement Docker

```bash
docker build -t smartlunch .
docker run -p 8080:8080 -v smartlunch_data:/data \
  -e RESEND_API_KEY="re_..." \
  -e Email__From="SmartLunch <noreply@votre-domaine.com>" \
  -e Email__EnableDevFallback="false" \
  smartlunch
```
