using System.Net;
using EventSeat.Web.Modules.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace EventSeat.Tests;

public sealed class MigrationOnlyDatabaseFixture : DatabaseFixture
{
    protected override bool SeedDemo => false;
}

public sealed class AccountMigrationTests(MigrationOnlyDatabaseFixture fixture) : IClassFixture<MigrationOnlyDatabaseFixture>
{
    [Fact]
    public async Task RegistrationWorksAfterMigrationsWithoutDemoSeed()
    {
        using var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        const string register = "/Identity/Account/Register";
        const string password = "Migration-Test!347";
        var email = $"migration-{Guid.NewGuid():N}@example.invalid";
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["Input.ConfirmPassword"] = password,
            ["__RequestVerificationToken"] = Phase1IntegrationTests.Token(await client.GetStringAsync(register))
        });
        using var response = await client.PostAsync(register, form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = Assert.IsType<IdentityUser>(await users.FindByEmailAsync(email));
        Assert.Equal(new[] { AccountRoles.User }, await users.GetRolesAsync(user));
    }

    [Fact]
    public async Task UpgradeGrantsUserToLegacyAccountAndPreservesExistingAdmin()
    {
        await using var db = fixture.CreateContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261110114206_InitialCatalogAndIdentity");
        var legacy = new IdentityUser("legacy@example.invalid") { Email = "legacy@example.invalid" };
        var admin = new IdentityUser("existing-admin@example.invalid") { Email = "existing-admin@example.invalid" };
        string adminRoleId;
        try
        {
            using var scope = fixture.Factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            Assert.True((await users.CreateAsync(legacy)).Succeeded);
            Assert.True((await users.CreateAsync(admin)).Succeeded);
            Assert.True((await users.AddToRoleAsync(admin, AccountRoles.Admin)).Succeeded);
            adminRoleId = (await roles.FindByNameAsync(AccountRoles.Admin))!.Id;
            Assert.Empty(await users.GetRolesAsync(legacy));
        }
        finally
        {
            await migrator.MigrateAsync();
        }

        using var upgraded = fixture.Factory.Services.CreateScope();
        var upgradedUsers = upgraded.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var upgradedRoles = upgraded.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.Equal(new[] { AccountRoles.User }, await upgradedUsers.GetRolesAsync(legacy));
        Assert.Equal(new[] { AccountRoles.Admin }, await upgradedUsers.GetRolesAsync(admin));
        Assert.Equal(adminRoleId, (await upgradedRoles.FindByNameAsync(AccountRoles.Admin))!.Id);
    }
}
