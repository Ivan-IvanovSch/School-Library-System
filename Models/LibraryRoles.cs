namespace SchoolLibrary.Models;

public static class LibraryRoles
{
    public const string User = "User";
    public const string Librarian = "Librarian";
    public const string Readers = User + "," + Librarian;
}
