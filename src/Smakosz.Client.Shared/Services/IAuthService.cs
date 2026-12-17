using Smakosz.Client.Models;

namespace Smakosz.Client.Services;

public interface IAuthService
{
    Task<ApiResponse<LoginResponse>> LoginAsync(LoginRequest request);
    Task<ApiResponse<object>> RegisterAsync(RegisterRequest request);
    Task<ApiResponse<LoginResponse>> VerifyEmailAsync(VerifyEmailRequest request);
    Task<ApiResponse<LoginResponse>> RefreshTokenAsync(string refreshToken);
    Task LogoutAsync();
    Task<ApiResponse<object>> ForgotPasswordAsync(string email, string? turnstileToken = null);
    Task<ApiResponse<object>> ResetPasswordAsync(string email, string code, string newPassword);
    Task<ApiResponse<LoginResponse>> Verify2faAsync(string email, string code);
    Task<ApiResponse<object>> Resend2faAsync(string email);
    Task<ApiResponse<object>> ResendVerificationAsync(string email, string? turnstileToken = null);
    Task<ApiResponse<object>> AcceptInviteAsync(string email, string code, string newPassword);
}
