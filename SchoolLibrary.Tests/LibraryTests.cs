using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using SchoolLibrary.Controllers;
using SchoolLibrary.Models;
using SchoolLibrary.Repositories;
using SchoolLibrary.ViewModels;

namespace SchoolLibrary.Tests;

[TestFixture]
public class LibraryTests
{
    private SqliteConnection _connection = null!;
    private SchoolLibraryContext _db = null!;

    [SetUp]
    public void OpenDatabase()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _db = new SchoolLibraryContext(new DbContextOptionsBuilder<SchoolLibraryContext>()
            .UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
    }

    [TearDown]
    public void CloseDatabase()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [TestCase("title", "ABC")]
    [TestCase("title-desc", "CBA")]
    [TestCase("author", "BCA")]
    [TestCase("author-desc", "ACB")]
    public async Task SortOrdersBySelectedField(string sort, string titles)
    {
        _db.AddRange(new Book { Title = "A", Author = "Z", IsAvailable = true },
            new Book { Title = "B", Author = "X", IsAvailable = true },
            new Book { Title = "C", Author = "Y", IsAvailable = true });
        await _db.SaveChangesAsync();
        var result = await BookCatalog.LoadAsync(_db, null, null, sort, false, false);
        Assert.That(string.Concat(result.Books.Select(b => b.Title)), Is.EqualTo(titles));
    }

    [Test]
    public async Task RecentWindowIsFixedBeforeFiltering()
    {
        for (int id = 1; id <= 15; id++)
            _db.Add(new Book { Id = id, Title = $"Entry {id}", IsAvailable = id != 15 });
        await _db.SaveChangesAsync();
        var all = await BookCatalog.LoadAsync(_db, null, null, null, true, true);
        var visible = await BookCatalog.LoadAsync(_db, null, null, null, false, true);
        Assert.That(all.Books.Select(b => b.Id), Is.EqualTo(Enumerable.Range(4, 12).Reverse()));
        Assert.That(visible.Books.Select(b => b.Id), Is.EqualTo(Enumerable.Range(4, 11).Reverse()));
    }

    [TestCase(false, 1)]
    [TestCase(true, 2)]
    public async Task SearchMatchesTitleOrAuthorWithinCategory(bool includeUnavailable, int count)
    {
        _db.AddRange(new Book { Title = "Moon", Category = "Fiction", IsAvailable = true },
            new Book { Author = "Moon", Category = "Fiction", IsAvailable = false },
            new Book { Title = "Moon", Category = "Poetry", IsAvailable = true },
            new Book { Title = "Other", Category = "Fiction", IsAvailable = true });
        await _db.SaveChangesAsync();
        var result = await BookCatalog.LoadAsync(_db, "Fiction", " oo ", null, includeUnavailable, false);
        Assert.That(result.Books.Count(), Is.EqualTo(count));
    }

    [Test]
    public async Task CoverSurvivesCreateAndDeleteRemovesBookAndFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var covers = new CoverStorage(new TestEnvironment { ContentRootPath = directory.FullName });
            var controller = new BooksController(_db, covers, NullLogger<BooksController>.Instance);
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
            var png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
            using var stream = new MemoryStream(png);
            var model = new BookEntryViewModel { Title = "Sky", Author = "Lee", Category = "Art",
                CoverImage = new FormFile(stream, 0, stream.Length, "CoverImage", "cover.png") };
            Assert.That(await controller.Create(model), Is.TypeOf<RedirectToActionResult>());
            int id = (await _db.Books.SingleAsync()).Id;
            var image = (FileContentResult)await controller.Cover(id);
            Assert.That(image.ContentType, Is.EqualTo("image/png"));
            Assert.That(image.FileContents, Is.EqualTo(png));
            Assert.That(await controller.Delete(id), Is.TypeOf<RedirectToActionResult>());
            Assert.That(covers.Exists(id), Is.False);
            Assert.That(await controller.Cover(id), Is.TypeOf<NotFoundResult>());
            Assert.That(await controller.Delete(id), Is.TypeOf<NotFoundResult>());
        }
        finally { directory.Delete(true); }
    }

    [TestCase("Create")]
    [TestCase("Edit")]
    [TestCase("Delete")]
    public void EveryWriteActionRequiresLibrarianAndPostForgeryProtection(string name)
    {
        var methods = typeof(BooksController).GetMethods().Where(m => m.Name == name).ToList();
        Assert.That(methods, Is.Not.Empty);
        foreach (var method in methods)
        {
            Assert.That(method.GetCustomAttribute<AuthorizeAttribute>()?.Roles, Is.EqualTo("Librarian"));
            if (method.GetCustomAttribute<HttpPostAttribute>() != null)
                Assert.That(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>(), Is.Not.Null);
        }
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "SchoolLibrary";
        public string EnvironmentName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = "";
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
