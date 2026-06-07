# back-pvzf-modding

API .NET dédiée au boilerplate d'authentification et gestion utilisateur.

## Inclus
- Authentification JWT + refresh token
- Vérification email + reset password
- Gestion profil utilisateur
- Gestion admin des utilisateurs
- Système d'amis
- Notifications temps réel via SignalR (`/api/hubs/notification`)

## Exclu
- Tout ce qui concerne les cartes, decks, gameplay

## Démarrage
```bash
dotnet restore ./back-boiler-auth.csproj
dotnet run --project ./back-boiler-auth.csproj
```
