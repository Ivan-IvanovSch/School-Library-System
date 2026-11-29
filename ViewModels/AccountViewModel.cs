namespace SchoolLibrary.ViewModels;

public class AccountViewModel : RoleSelection
{
    public string Name { get; set; } = "";

    public string Username { get; set; } = "";

    public string Email { get; set; } = "";
}