using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LostFound.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Account;

public class RegisterModel : PageModel
{ private readonly UserRepository _users;
private readonly IPasswordHasher<UserAccount> _passwordHasher;

public RegisterModel(
    UserRepository users,
    IPasswordHasher<UserAccount> passwordHasher)
{
    _users = users;
    _passwordHasher = passwordHasher;
}

public bool RegistrationSucceeded { get; private set; }
    [BindProperty]
    public RegisterInput Input { get; set; } = new();

public async Task<IActionResult> OnPostAsync()
{
    if (!ModelState.IsValid)
    {
        return Page();
    }

    string name = Input.DisplayName.Trim();
    string email = Input.Email.Trim().ToLowerInvariant();

    if (name.Length < 2)
    {
        ModelState.AddModelError(
            "Input.DisplayName",
            "Ім'я має містити щонайменше 2 символи.");

        return Page();
    }

    var existingUser = await _users.GetByEmailAsync(email);

    if (existingUser != null)
    {
        ModelState.AddModelError(
            "Input.Email",
            "Користувач із таким email уже існує.");

        return Page();
    }

    var user = new UserAccount
    {
        DisplayName = name,
        Email = email
    };

    string passwordHash =
        _passwordHasher.HashPassword(user, Input.Password);

    try
    {
        await _users.CreateAsync(name, email, passwordHash);
    }
    catch (SqlException ex) when (ex.Number is 2601 or 2627)
    {
        ModelState.AddModelError(
            "Input.Email",
            "Користувач із таким email уже існує.");

        return Page();
    }

   RegistrationSucceeded = true;
Input = new RegisterInput();
ModelState.Clear();

return Page();
}

    public class RegisterInput
    {
        [Required(ErrorMessage = "Введіть ім'я")]
        [StringLength(100, MinimumLength = 2)]
        public string DisplayName { get; set; } = "";

        [Required(ErrorMessage = "Введіть email")]
        [EmailAddress(ErrorMessage = "Некоректний email")]
        [StringLength(255)]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Введіть пароль")]
        [StringLength(128, MinimumLength = 8,
            ErrorMessage = "Пароль має містити від 8 до 128 символів")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        [Required(ErrorMessage = "Підтвердіть пароль")]
        [Compare(nameof(Password),
            ErrorMessage = "Паролі не збігаються")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = "";
    }
}