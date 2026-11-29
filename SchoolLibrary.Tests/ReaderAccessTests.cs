using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NUnit.Framework;
using SchoolLibrary.Models;
using SchoolLibrary.Repositories;

namespace SchoolLibrary.Tests;

[TestFixture]
public class ReaderAccessTests
{
    [TestCase("User")]
    [TestCase("Librarian")]
    public async Task RegistrationAndProfileRoleControlAccess(string signupRole)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<SchoolLibraryContext>>();
                services.AddDbContext<SchoolLibraryContext>(o => o.UseSqlite(connection));
            }));
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolLibraryContext>();
        await db.Database.EnsureCreatedAsync();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        await roles.CreateAsync(new IdentityRole(LibraryRoles.User));
        await roles.CreateAsync(new IdentityRole(LibraryRoles.Librarian));
        db.Books.Add(new Book { Title = "<b>Test book</b>", IsAvailable = true });
        await db.SaveChangesAsync();
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        var anonymous = await client.GetAsync("/Books");
        Assert.That(anonymous.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/Login"));

        var form = await client.GetStringAsync("/Account/Register");
        var token = Regex.Match(form, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.That(token, Is.Not.Empty);
        var signup = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(
            new Dictionary<string, string> {
                ["Role"] = signupRole, ["Username"] = "reader", ["Email"] = "reader@example.org",
                ["Password"] = "Book12345", ["ConfirmPassword"] = "Book12345",
                ["__RequestVerificationToken"] = token
            }));
        Assert.That(signup.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));

        // An existing localhost Identity cookie can still contain a valid, pre-role ticket.
        var authCookie = signup.Headers.GetValues("Set-Cookie")
            .Select(header => header.Split(';')[0])
            .Single(cookie => cookie.StartsWith("SchoolLibrary.Identity.v2=", StringComparison.Ordinal));
        using var oldSession = app.CreateClient(new WebApplicationFactoryClientOptions {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false });
        oldSession.DefaultRequestHeaders.Add("Cookie",
            ".AspNetCore.Identity.Application=" + authCookie.Split('=', 2)[1]);
        var oldHome = await oldSession.GetAsync("/");
        Assert.That(oldHome.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(oldHome.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/Login"));
        Assert.That((await client.GetAsync("/")).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var expected = signupRole == "Librarian" ? HttpStatusCode.OK : HttpStatusCode.Redirect;
        Assert.That((await client.GetAsync("/Books/Create")).StatusCode, Is.EqualTo(expected));
        foreach (var role in new[] { "Librarian", "User" })
        {
            var profile = await client.GetStringAsync("/Account");
            var roleToken = Regex.Match(profile, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            var saved = await client.PostAsync("/Account/ChangeRole", new FormUrlEncodedContent(
                new Dictionary<string, string> { ["Role"] = role, ["__RequestVerificationToken"] = roleToken }));
            Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(await client.GetStringAsync("/Account"), Does.Contain($"Your role is now {role}."));
            var memberships = await db.UserRoles.Join(db.Roles, ur => ur.RoleId, r => r.Id,
                (ur, r) => r.Name).ToListAsync();
            Assert.That(memberships, Is.EqualTo(new[] { role }));
            if (role == "Librarian")
                Assert.That((await client.GetAsync("/Books/Create")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        var catalog = await client.GetAsync("/Books?q=Test");
        Assert.That(catalog.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(catalog.Headers.GetValues("Content-Security-Policy").Single(),
            Does.Contain("script-src 'self'"));
        var html = await catalog.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("&lt;b&gt;Test book&lt;/b&gt;"));
        Assert.That(html, Does.Not.Contain("<b>Test book</b>"));
        Assert.That(html, Does.Not.Contain("href=\"/Books/Create\""));

        var denied = await client.GetAsync("/Books/Create");
        Assert.That(denied.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/AccessDenied"));
        var delete = await client.PostAsync("/Books/Delete/1", null);
        Assert.That(delete.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/AccessDenied"));
        Assert.That(await db.Books.CountAsync(), Is.EqualTo(1));
    }
}
