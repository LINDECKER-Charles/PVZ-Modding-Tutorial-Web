using System.Security.Claims;
using BoilerplateJWT.Domain.Authorization;
using Xunit;

namespace BoilerplateJWT.Tests.DomainLayer
{
    public class RolesTests
    {
        // --- Rank ---

        [Theory]
        [InlineData(Roles.SuperAdmin, 5)]
        [InlineData(Roles.Admin, 4)]
        [InlineData(Roles.Moderateur, 3)]
        [InlineData(Roles.Moddeur, 2)]
        [InlineData(Roles.User, 1)]
        [InlineData(Roles.Banned, 0)]
        public void Rank_KnownRoles_ReturnsExpected(string role, int expected) =>
            Assert.Equal(expected, Roles.Rank(role));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("UNKNOWN")]
        [InlineData("user")] // case-sensitive : minuscule = inconnu
        public void Rank_UnknownOrNull_DefaultsToUser(string? role) =>
            Assert.Equal(1, Roles.Rank(role));

        // --- IsValid ---

        [Theory]
        [InlineData(Roles.User)]
        [InlineData(Roles.Banned)]
        [InlineData(Roles.Moddeur)]
        [InlineData(Roles.Moderateur)]
        [InlineData(Roles.Admin)]
        [InlineData(Roles.SuperAdmin)]
        public void IsValid_KnownRoles_True(string role) =>
            Assert.True(Roles.IsValid(role));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("user")]
        [InlineData("GUEST")]
        public void IsValid_UnknownOrNull_False(string? role) =>
            Assert.False(Roles.IsValid(role));

        // --- PublicRole ---

        [Fact]
        public void PublicRole_Moddeur_RevealsModdeur() =>
            Assert.Equal(Roles.Moddeur, Roles.PublicRole(Roles.Moddeur));

        [Theory]
        [InlineData(Roles.User)]
        [InlineData(Roles.Banned)]
        [InlineData(Roles.Moderateur)]
        [InlineData(Roles.Admin)]
        [InlineData(Roles.SuperAdmin)]
        [InlineData(null)]
        [InlineData("UNKNOWN")]
        public void PublicRole_NonModdeur_RabattuSurUser(string? role) =>
            Assert.Equal(Roles.User, Roles.PublicRole(role));

        // --- CanActOn : strictement supérieur ---

        [Theory]
        [InlineData(Roles.SuperAdmin, Roles.Admin)]
        [InlineData(Roles.SuperAdmin, Roles.Moderateur)]
        [InlineData(Roles.SuperAdmin, Roles.Moddeur)]
        [InlineData(Roles.SuperAdmin, Roles.User)]
        [InlineData(Roles.SuperAdmin, Roles.Banned)]
        [InlineData(Roles.Admin, Roles.Moderateur)]
        [InlineData(Roles.Admin, Roles.Moddeur)]
        [InlineData(Roles.Admin, Roles.User)]
        [InlineData(Roles.Admin, Roles.Banned)]
        [InlineData(Roles.Moderateur, Roles.Moddeur)]
        [InlineData(Roles.Moderateur, Roles.User)]
        [InlineData(Roles.Moderateur, Roles.Banned)]
        [InlineData(Roles.Moddeur, Roles.User)]
        [InlineData(Roles.Moddeur, Roles.Banned)]
        [InlineData(Roles.User, Roles.Banned)]
        public void CanActOn_StrictlyHigher_True(string actor, string target) =>
            Assert.True(Roles.CanActOn(actor, target));

        // --- CanActOn : rang égal refusé ---

        [Theory]
        [InlineData(Roles.SuperAdmin)]
        [InlineData(Roles.Admin)]
        [InlineData(Roles.Moderateur)]
        [InlineData(Roles.Moddeur)]
        [InlineData(Roles.User)]
        [InlineData(Roles.Banned)]
        public void CanActOn_EqualRank_False(string role) =>
            Assert.False(Roles.CanActOn(role, role));

        // --- CanActOn : rang inférieur refusé ---

        [Theory]
        [InlineData(Roles.Admin, Roles.SuperAdmin)]
        [InlineData(Roles.Moderateur, Roles.Admin)]
        [InlineData(Roles.Moddeur, Roles.Moderateur)]
        [InlineData(Roles.User, Roles.Moddeur)]
        [InlineData(Roles.Banned, Roles.User)]
        public void CanActOn_StrictlyLower_False(string actor, string target) =>
            Assert.False(Roles.CanActOn(actor, target));

        [Fact]
        public void CanActOn_BannedActor_CannotActOnUser() =>
            Assert.False(Roles.CanActOn(Roles.Banned, Roles.User));

        [Fact]
        public void CanActOn_NullActor_TreatedAsUserRank()
        {
            // null -> rank 1 (User). Outranks Banned (0), not User.
            Assert.True(Roles.CanActOn(null, Roles.Banned));
            Assert.False(Roles.CanActOn(null, Roles.User));
            Assert.False(Roles.CanActOn(null, Roles.Moddeur));
        }

        // --- RoleOf ---

        [Fact]
        public void RoleOf_WithRoleClaim_ReturnsValue()
        {
            ClaimsPrincipal principal = new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Role, Roles.Admin)
            }));

            Assert.Equal(Roles.Admin, Roles.RoleOf(principal));
        }

        [Fact]
        public void RoleOf_WithoutRoleClaim_ReturnsNull()
        {
            ClaimsPrincipal principal = new(new ClaimsIdentity());
            Assert.Null(Roles.RoleOf(principal));
        }

        // --- Policies (constantes de composition) ---

        [Fact]
        public void Policies_ComposeExpectedRoles()
        {
            Assert.Equal("MODDEUR,ADMIN,SUPER_ADMIN", Roles.ModdeurPolicy);
            Assert.Equal("MODERATEUR,ADMIN,SUPER_ADMIN", Roles.ModerationPolicy);
            Assert.Equal("ADMIN,SUPER_ADMIN", Roles.AdminPolicy);
        }
    }
}
