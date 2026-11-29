using Microsoft.EntityFrameworkCore;
using SchoolLibrary.Models;
using SchoolLibrary.ViewModels;

namespace SchoolLibrary.Repositories;

public static class BookCatalog
{
    private static readonly string[] Colors =
        { "#af9878", "#927b5c", "#6d5e49", "#8c816f", "#756348" };

    public static BookCard ToCard(Book book) => new(book.Id, book.Title ?? "",
        book.Author ?? "", book.Category ?? "", Colors[(int)((uint)book.Id % (uint)Colors.Length)]);

    public static IQueryable<Book> SelectBooks(IQueryable<Book> books, CatalogViewModel options)
    {
        if (options.NewEntries)
            books = books.OrderByDescending(b => b.Id).Take(12);

        if (!options.IncludeUnavailable)
            books = books.Where(b => b.IsAvailable == true);
        if (!string.IsNullOrWhiteSpace(options.Category))
            books = books.Where(b => b.Category == options.Category);
        if (!string.IsNullOrWhiteSpace(options.Q))
        {
            var term = options.Q.Trim();
            books = books.Where(b => (b.Title != null && b.Title.Contains(term)) ||
                                     (b.Author != null && b.Author.Contains(term)));
        }

        return options.Sort switch
        {
            "author" => books.OrderBy(b => b.Author).ThenBy(b => b.Title).ThenBy(b => b.Id),
            "author-desc" => books.OrderByDescending(b => b.Author).ThenBy(b => b.Title).ThenBy(b => b.Id),
            "title-desc" => books.OrderByDescending(b => b.Title).ThenBy(b => b.Id),
            "title" => books.OrderBy(b => b.Title).ThenBy(b => b.Id),
            _ when options.NewEntries => books.OrderByDescending(b => b.Id),
            _ => books.OrderBy(b => b.Title).ThenBy(b => b.Id)
        };
    }

    public static async Task<CatalogViewModel> LoadAsync(SchoolLibraryContext context,
        string? category, string? q, string? sort, bool includeUnavailable, bool newEntries)
    {
        var books = context.Books.AsNoTracking();
        var model = new CatalogViewModel
        {
            Q = q?.Trim(), Sort = sort, Category = category?.Trim(),
            NewEntries = newEntries, IncludeUnavailable = includeUnavailable,
            Heading = newEntries ? "New entries" : category ?? "Everything",
            Categories = await books.Where(b => b.Category != null && b.Category != "")
                .Select(b => b.Category!).Distinct().OrderBy(c => c).ToListAsync()
        };
        model.Books = (await SelectBooks(books, model).ToListAsync()).Select(ToCard).ToList();
        return model;
    }
}
