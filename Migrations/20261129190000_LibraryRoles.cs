using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SchoolLibrary.Repositories;

namespace SchoolLibrary.Migrations;

[DbContext(typeof(SchoolLibraryContext))]
[Migration("20261129190000_LibraryRoles")]
public class LibraryRoles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp)
            SELECT NEWID(), r.Name, UPPER(r.Name), NEWID()
            FROM (VALUES ('User'), ('Librarian')) r(Name)
            WHERE NOT EXISTS (SELECT 1 FROM AspNetRoles WHERE NormalizedName = UPPER(r.Name));

            INSERT INTO AspNetUserRoles (UserId, RoleId)
            SELECT u.Id, r.Id FROM AspNetUsers u CROSS JOIN AspNetRoles r
            WHERE r.NormalizedName = 'USER' AND NOT EXISTS (
                SELECT 1 FROM AspNetUserRoles ur WHERE ur.UserId = u.Id AND ur.RoleId = r.Id);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Memberships may have been granted by administrators. Preserve them on rollback.
    }
}
