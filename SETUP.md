# Running SchoolLibrary

Open SchoolLibrary.sln in Visual Studio with the .NET 8 SDK. Check that the
DefaultConnection in appsettings.Development.json points to your SchoolLibrary
SQL Server database. In Package Manager Console select SchoolLibrary as the
default project and run:

```powershell
Update-Database -Context SchoolLibraryContext
```

Start the app and register or sign in. The LibraryRoles migration creates the
User and Librarian roles and grants existing accounts User access. During registration, choose User or Librarian. On the Account page, choose a
role and click Save role to change it immediately. Users can browse and search.
Anyone who selects Librarian can also create, edit, and delete books.

## Covers and tests

Uploaded covers live in App_Data/BookCovers under the application's content
root. Give the running app write access to that directory and keep it alongside
database backups or when moving the project.

Run the NUnit tests from Test Explorer, or run `dotnet test SchoolLibrary.sln`
from the solution directory. The tests use a temporary SQLite database and
temporary files.
