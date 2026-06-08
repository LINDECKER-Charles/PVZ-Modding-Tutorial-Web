namespace BoilerplateJWT.API_Layer.Hubs.Core
{
    /// <summary>
    /// Registre de présence des utilisateurs connectés au hub temps réel.
    /// </summary>
    /// <remarks>
    /// Implémentation IN-MEMORY, valable UNIQUEMENT en single-instance : le compteur
    /// de connexions est local au process. En scale-out (plusieurs instances derrière
    /// un load-balancer) il faut un backplane partagé (Redis) pour agréger la présence.
    /// Follow-up documenté — non bloquant pour la phase actuelle.
    /// </remarks>
    public interface IPresenceTracker
    {
        /// <summary>Incrémente le nombre de connexions de l'utilisateur. Retourne true si c'est sa 1re.</summary>
        bool Connect(int userId);

        /// <summary>Décrémente. Retourne true si l'utilisateur n'a plus aucune connexion.</summary>
        bool Disconnect(int userId);

        /// <summary>True si l'utilisateur a au moins une connexion active sur cette instance.</summary>
        bool IsOnline(int userId);
    }
}
