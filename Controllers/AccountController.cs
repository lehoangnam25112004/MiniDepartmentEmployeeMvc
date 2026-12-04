using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MiniDepartmentEmployeeMvc.Data;
using MiniDepartmentEmployeeMvc.Models;
using MiniDepartmentEmployeeMvc.Services;

namespace MiniDepartmentEmployeeMvc.Controllers;

public class AccountController(
    UserManager<IdentityUser> users,
    SignInManager<IdentityUser> signIn,
    ApplicationDbContext context,
    AccountEmailSender emailSender,
    AccountLinkBuilder links,
    ILogger<AccountController> logger) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = new IdentityUser { UserName = model.Email.Trim(), Email = model.Email.Trim() };
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            var result = await users.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                AddErrors(result);
                return View(model);
            }

            var roleResult = await users.AddToRoleAsync(user, "User");
            if (!roleResult.Succeeded)
            {
                logger.LogError("Could not assign the User role: {Errors}", string.Join("; ", roleResult.Errors.Select(error => error.Description)));
                ModelState.AddModelError(string.Empty, "Không thể hoàn tất đăng ký. Vui lòng thử lại.");
                return View(model);
            }

            await transaction.CommitAsync();
        }

        try
        {
            await SendConfirmationAsync(user);
            return Message("Đăng ký thành công. Vui lòng kiểm tra email để xác thực tài khoản.");
        }
        catch (EmailDeliveryException exception)
        {
            logger.LogError(exception, "Could not send account confirmation.");
            return Message("Đã tạo tài khoản nhưng không gửi được email. Vui lòng dùng chức năng gửi lại email xác thực.");
        }
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var result = await signIn.PasswordSignInAsync(model.Email.Trim(), model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "Tài khoản tạm thời bị khóa. Vui lòng thử lại sau."
            : "Đăng nhập không thành công. Hãy kiểm tra thông tin và xác thực email.");
        return View(model);
    }

    [HttpPost, Authorize, PermissionExempt]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? code)
    {
        if (string.IsNullOrEmpty(userId) || !TryDecodeToken(code, out var token))
        {
            return Message("Liên kết xác thực không hợp lệ.");
        }

        var user = await users.FindByIdAsync(userId);
        if (user is null || !(await users.ConfirmEmailAsync(user, token)).Succeeded)
        {
            return Message("Không thể xác thực email. Liên kết có thể đã hết hạn hoặc không hợp lệ.");
        }

        return Message("Email đã được xác thực. Bạn có thể đăng nhập.");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResendEmailConfirmation() => View(new EmailViewModel());

    [HttpPost, AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendEmailConfirmation(EmailViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await users.FindByEmailAsync(model.Email.Trim());
        if (user is not null && !await users.IsEmailConfirmedAsync(user))
        {
            try
            {
                await SendConfirmationAsync(user);
            }
            catch (EmailDeliveryException exception)
            {
                logger.LogError(exception, "Could not resend account confirmation.");
                ModelState.AddModelError(string.Empty, "Không thể gửi email. Vui lòng thử lại sau.");
                return View(model);
            }
        }

        return Message("Nếu tài khoản cần xác thực, email xác thực đã được gửi.");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View(new EmailViewModel());

    [HttpPost, AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(EmailViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await users.FindByEmailAsync(model.Email.Trim());
        if (user is not null && await users.IsEmailConfirmedAsync(user))
        {
            var token = EncodeToken(await users.GeneratePasswordResetTokenAsync(user));
            var relativeUrl = Url.Action(nameof(ResetPassword), "Account", new { userId = user.Id, code = token })
                ?? throw new InvalidOperationException("Could not generate the password reset URL.");
            try
            {
                await emailSender.SendLinkAsync(user.Email!, "Đặt lại mật khẩu", links.Build(relativeUrl));
            }
            catch (EmailDeliveryException exception)
            {
                logger.LogError(exception, "Could not send password reset email.");
                ModelState.AddModelError(string.Empty, "Không thể gửi email. Vui lòng thử lại sau.");
                return View(model);
            }
        }

        return Message("Nếu tài khoản đã xác thực tồn tại, hướng dẫn đặt lại mật khẩu đã được gửi.");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPassword(string? userId, string? code)
    {
        if (string.IsNullOrEmpty(userId) || !TryDecodeToken(code, out _))
        {
            return Message("Liên kết đặt lại mật khẩu không hợp lệ.");
        }

        return View(new ResetPasswordViewModel { UserId = userId, Code = code! });
    }

    [HttpPost, AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (!TryDecodeToken(model.Code, out var token))
        {
            return Message("Liên kết đặt lại mật khẩu không hợp lệ.");
        }

        var user = await users.FindByIdAsync(model.UserId);
        if (user is null || !await users.IsEmailConfirmedAsync(user))
        {
            return Message("Không thể đặt lại mật khẩu. Liên kết có thể đã hết hạn hoặc không hợp lệ.");
        }

        var result = await users.ResetPasswordAsync(user, token, model.Password);
        if (!result.Succeeded)
        {
            AddErrors(result);
            return View(model);
        }

        return Message("Mật khẩu đã được đặt lại. Bạn có thể đăng nhập.");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => Message("Bạn không có quyền truy cập chức năng này.");

    private async Task SendConfirmationAsync(IdentityUser user)
    {
        var token = EncodeToken(await users.GenerateEmailConfirmationTokenAsync(user));
        var relativeUrl = Url.Action(nameof(ConfirmEmail), "Account", new { userId = user.Id, code = token })
            ?? throw new InvalidOperationException("Could not generate the email confirmation URL.");
        await emailSender.SendLinkAsync(user.Email!, "Xác thực tài khoản", links.Build(relativeUrl));
    }

    private IActionResult Message(string message) => View("Message", message);

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    private static string EncodeToken(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static bool TryDecodeToken(string? code, out string token)
    {
        token = string.Empty;
        if (string.IsNullOrEmpty(code)) return false;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
