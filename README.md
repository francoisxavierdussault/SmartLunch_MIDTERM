# SmartLunch - Systeme de Gestion des Repas Scolaires

College LaSalle Montreal  
Techniques de l'informatique - Programmation (420.BP)  
Developpement d'applications Web Serveur II (420-DW4-AS)  
Enseignante : Salima Hassaine  

---

## Presentation du Projet

SmartLunch est une application Web transactionnelle developpee avec ASP.NET Core (.NET 10), Entity Framework Core et SQLite. Elle permet aux parents d'eleves de commander des repas chauds pour leurs enfants, de gerer leurs preferences et allergies, et offre au personnel administratif les outils pour gerer les menus, les rapports de cuisine et les fermetures exceptionnelles.

---

## Comptes de Test

La base de donnees initialise automatiquement les comptes suivants :

| Role | Courriel | Mot de passe | Description |
| :--- | :--- | :--- | :--- |
| **Parent** | `parent@smartlunch.com` | `Parent123!` | 2 enfants (Emma classe E-31, Lucas classe E-42), 25,00 $ de credits |
| **Administrateur** | `admin@smartlunch.com` | `Admin123!` | Gestion des repas, menus 3 choix, rapport cuisine et fermeture exceptionnelle |

---

## Fonctionnalites

### 1. Fonctionnalites Parent (50 points)
- Inscription et gestion des enfants (classe, preferences, allergies).
- Calendrier mensuel par enfant avec 3 choix de repas par jour.
- Indicateurs de repas populaire et gestion des repas favoris.
- Commande de repas avec option de portion supplementaire (+1,50 $) et deduction des credits disponibles.
- Affichage des avertissements d'allergies lors de la selection d'un repas a risque.
- Modification et annulation permises le jour meme avant 08 h 30 avec remboursement en credits.

### 2. Fonctionnalites Administrateur (40 points)
- Gestion du catalogue des repas (nom, description, prix, allergenes, popularite).
- Planification des menus scolaires (association de 3 repas par jour ou fermeture pedagogique).
- Consultation des commandes du jour avec synthese des portions pour la cuisine.
- Annulation exceptionnelle (tempete de neige) avec cloture de la journee et remboursement automatique des parents.

### 3. Application et Navigation (10 points)
- Authentification ASP.NET Core Identity avec roles Parent et Administrator.
- Controle d'acces et separation stricte des donnees.
- Interface minimaliste basee sur Bootstrap standard.
