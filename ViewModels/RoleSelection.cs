using System.ComponentModel.DataAnnotations;
using SchoolLibrary.Models;

namespace SchoolLibrary.ViewModels;

public class RoleSelection
{
    [Required, AllowedValues(LibraryRoles.User, LibraryRoles.Librarian)]
    public string Role { get; set; } = LibraryRoles.User;
}
