using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace EventSeat.Web.Modules.Accounts;

public static class AccountRoles
{
    public const string User = "User";
    public const string Admin = "Admin";
    public const string AdminPolicy = "AdminOnly";
}

public abstract class CredentialsInput
{
    [Required(ErrorMessage = "Vui lòng nhập email."), EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(256, ErrorMessage = "Email tối đa 256 ký tự.")]
    [Display(Name = "Email")] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu."), DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")] public string Password { get; set; } = "";
}

public sealed class LoginInput : CredentialsInput
{
    [Display(Name = "Duy trì đăng nhập")] public bool RememberMe { get; set; }
}

public sealed class RegisterInput : CredentialsInput
{
    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu."), DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
    [Display(Name = "Nhập lại mật khẩu")] public string ConfirmPassword { get; set; } = "";
}

public sealed class VietnameseIdentityErrors : IdentityErrorDescriber
{
    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
    public override IdentityError DefaultError() => Error("Default", "Không thể xử lý tài khoản. Vui lòng thử lại.");
    public override IdentityError DuplicateEmail(string email) => Error("DuplicateEmail", "Email này đã được đăng ký.");
    public override IdentityError DuplicateUserName(string userName) => DuplicateEmail(userName);
    public override IdentityError InvalidEmail(string? email) => Error("InvalidEmail", "Email không hợp lệ.");
    public override IdentityError InvalidUserName(string? userName) => Error("InvalidUserName", "Email chứa ký tự không được hỗ trợ.");
    public override IdentityError PasswordTooShort(int length) => Error("PasswordTooShort", $"Mật khẩu phải có ít nhất {length} ký tự.");
    public override IdentityError PasswordRequiresDigit() => Error("Digit", "Mật khẩu cần ít nhất một chữ số.");
    public override IdentityError PasswordRequiresLower() => Error("Lower", "Mật khẩu cần ít nhất một chữ thường.");
    public override IdentityError PasswordRequiresUpper() => Error("Upper", "Mật khẩu cần ít nhất một chữ hoa.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error("Symbol", "Mật khẩu cần ít nhất một ký tự đặc biệt.");
}
