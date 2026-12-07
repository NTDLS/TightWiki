using TightWiki.Plugin;

namespace TightWiki.Library
{
    /// <summary>
    /// Decides whether a visitor may see the contribution leaderboard, based on the "Leaderboard Visibility" configuration value.
    /// The values are, from least to most restrictive: Everyone, Authenticated, Member, Contributor, Moderator, Administrator.
    /// </summary>
    public static class LeaderboardVisibility
    {
        public const string Everyone = "Everyone";
        public const string Authenticated = "Authenticated";

        /// <summary>
        /// The values offered for the configuration entry, from least to most restrictive.
        /// </summary>
        public static readonly string[] Values =
        [
            Everyone,
            Authenticated,
            nameof(TwRoles.Member),
            nameof(TwRoles.Contributor),
            nameof(TwRoles.Moderator),
            nameof(TwRoles.Administrator)
        ];

        /// <summary>
        /// Returns the value if it is one of the <see cref="Values"/>, otherwise "Administrator" (fail closed).
        /// </summary>
        public static string Normalize(string? value)
        {
            if (value != null && Array.IndexOf(Values, value) >= 0)
            {
                return value;
            }
            return nameof(TwRoles.Administrator);
        }

        /// <summary>
        /// Returns true if the visitor may see the leaderboard.
        /// An empty or unknown configured value is treated as "Administrator".
        /// </summary>
        /// <param name="configuredValue">The value of the "Leaderboard Visibility" configuration entry.</param>
        /// <param name="isAuthenticated">True if the visitor is signed in.</param>
        /// <param name="isAdministrator">True if the visitor is a member of the Administrator role.</param>
        /// <param name="builtInRoleNames">The names of the built-in roles (Member, Contributor, Moderator, Administrator) the visitor belongs to.
        /// Other names, such as custom roles, are ignored.</param>
        public static bool IsVisibleTo(string? configuredValue, bool isAuthenticated, bool isAdministrator, IEnumerable<string> builtInRoleNames)
        {
            if (isAdministrator)
            {
                return true;
            }

            int requiredLevel = Array.IndexOf(Values, configuredValue);
            if (requiredLevel < 0)
            {
                return false; //Unknown or empty value: only administrators.
            }

            if (configuredValue == Everyone)
            {
                return true;
            }

            if (isAuthenticated == false)
            {
                return false;
            }

            if (configuredValue == Authenticated)
            {
                return true;
            }

            //The built-in roles from the required one upwards (Member < Contributor < Moderator < Administrator).
            for (int level = requiredLevel; level < Values.Length; level++)
            {
                foreach (var roleName in builtInRoleNames)
                {
                    if (roleName == Values[level])
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
