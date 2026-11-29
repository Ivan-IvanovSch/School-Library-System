using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SchoolLibrary.Models;
using SchoolLibrary.Repositories;
using SchoolLibrary.ViewModels;
namespace SchoolLibrary.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<Account> _userManager;
    private readonly SignInManager<Account> _signInManager;


    public AccountController(UserManager<Account> userManager, SignInManager<Account> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [HttpGet]
    public IActionResult AccessDenied() => StatusCode(403, "This account does not have access to that page.");

    public IActionResult AccountWarning()
    {
        return View();
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> Index()
    {
        var account = await _userManager.GetUserAsync(User);
        if (account is null) return Challenge();
        return View(await ProfileAsync(account));
    }

    private async Task<AccountViewModel> ProfileAsync(Account account)
    {
        var name = $"{account.FirstName} {account.LastName}".Trim();
        return new AccountViewModel
        {
            Username = account.UserName ?? "",
            Name = name.Length == 0 ? account.UserName ?? "" : name,
            Email = account.Email ?? "",
            Role = await _userManager.IsInRoleAsync(account, LibraryRoles.Librarian)
                ? LibraryRoles.Librarian : LibraryRoles.User
        };
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(RoleSelection model, [FromServices] SchoolLibraryContext context)
    {
        var account = await _userManager.GetUserAsync(User);
        if (account is null) return Challenge();
        if (!ModelState.IsValid) return View("Index", await ProfileAsync(account));

        await using var transaction = await context.Database.BeginTransactionAsync();
        var roles = await _userManager.GetRolesAsync(account);
        var other = model.Role == LibraryRoles.User ? LibraryRoles.Librarian : LibraryRoles.User;
        var result = IdentityResult.Success;
        if (roles.Contains(other))
            result = await _userManager.RemoveFromRoleAsync(account, other);
        if (result.Succeeded && !roles.Contains(model.Role))
            result = await _userManager.AddToRoleAsync(account, model.Role);

        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View("Index", await ProfileAsync(account));
        }

        await transaction.CommitAsync();
        await _signInManager.RefreshSignInAsync(account);
        TempData["RoleMessage"] = $"Your role is now {model.Role}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Register()
    {
        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, [FromServices] SchoolLibrary.Repositories.SchoolLibraryContext context)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = new Account
        {
            UserName = model.Username,
            Email = model.Email
        };

        await using var transaction = await context.Database.BeginTransactionAsync();
        var result = await _userManager.CreateAsync(user, model.Password);

        if (result.Succeeded)
        {
            result = await _userManager.AddToRoleAsync(user, model.Role);
        }
        if (result.Succeeded)
        {
            await transaction.CommitAsync();
            await _signInManager.SignInAsync(user, isPersistent: false);

            return RedirectToAction("Index", "Home");
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult Login()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.FindByNameAsync(model.UsernameOrEmail);

        if (user == null)
        {
            user = await _userManager.FindByEmailAsync(model.UsernameOrEmail);
        }

        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Invalid login credentials.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true
        );

        if (result.Succeeded)
        {
            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(
            string.Empty,
            "Invalid login credentials."
        );

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();

        return RedirectToAction("Index", "Home");
    }
}