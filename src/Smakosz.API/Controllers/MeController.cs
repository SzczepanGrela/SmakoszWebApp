using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Smakosz.API.Middleware;
using Smakosz.Application.Common.Models;
using Smakosz.Application.Features.Me.Commands.ChangePassword;
using Smakosz.Application.Features.Me.Commands.FavoriteRestaurant;
using Smakosz.Application.Features.Me.Commands.FollowUser;
using Smakosz.Application.Features.Me.Commands.MarkAllNotificationsRead;
using Smakosz.Application.Features.Me.Commands.MarkNotificationRead;
using Smakosz.Application.Features.Me.Commands.RevokeAllSessions;
using Smakosz.Application.Features.Me.Commands.RevokeSession;
using Smakosz.Application.Features.Me.Commands.SaveDish;
using Smakosz.Application.Features.Me.Commands.UnfavoriteRestaurant;
using Smakosz.Application.Features.Me.Commands.UnfollowUser;
using Smakosz.Application.Features.Me.Commands.UnsaveDish;
using Smakosz.Application.Features.Me.Commands.RemovePushSubscription;
using Smakosz.Application.Features.Me.Commands.SavePushSubscription;
using Smakosz.Application.Features.Me.Commands.UpdateNotificationSettings;
using Smakosz.Application.Features.Me.Commands.DeleteAccount;
using Smakosz.Application.Features.Me.Commands.DeleteAvatar;
using Smakosz.Application.Features.Me.Commands.TwoFactor;
using Smakosz.Application.Features.Me.Commands.UpdateProfile;
using Smakosz.Application.Features.Me.Commands.UploadAvatar;
using Smakosz.Application.Features.Me.Queries.GetFavoriteRestaurants;
using Smakosz.Application.Features.Me.Queries.GetMyFollowers;
using Smakosz.Application.Features.Me.Queries.GetMyFollowing;
using Smakosz.Application.Features.Me.Queries.GetMyNotifications;
using Smakosz.Application.Features.Me.Queries.GetMyProfile;
using Smakosz.Application.Features.Me.Queries.GetMyRestaurantTickets;
using Smakosz.Application.Features.Me.Queries.GetMyReviews;
using Smakosz.Application.Features.Me.Queries.GetMySessions;
using Smakosz.Application.Features.Me.Queries.GetNotificationSettings;
using Smakosz.Application.Features.Me.Queries.GetSavedDishes;
using Smakosz.Application.Features.Me.Queries.GetUnreadNotificationCount;
using Smakosz.Infrastructure.Configuration;

namespace Smakosz.API.Controllers;

[Authorize]
[Route("api/me")]
public class MeController : ApiController
{
    private readonly IMediator _mediator;
    private readonly IConfiguration _configuration;

    public MeController(IMediator mediator, IConfiguration configuration)
    {
        _mediator = mediator;
        _configuration = configuration;
    }

    [HttpGet]
    public async Task<IActionResult> GetMyProfile()
    {
        var result = await _mediator.Send(new GetMyProfileQuery());
        return ToActionResult(result);
    }

    [HttpPut]
    [PublicAccountWrite]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileCommand command)
    {
        if (PublicAccounts.IsPublicHost(_configuration, Request.Host.Host))
            command = command with { Bio = null, AvatarUrl = null };

        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpPut("password")]
    [PublicAccountWrite]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpGet("following")]
    public async Task<IActionResult> GetMyFollowing(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _mediator.Send(new GetMyFollowingQuery(new PaginationParams(page, pageSize)));
        return ToActionResult(result);
    }

    [HttpGet("followers")]
    public async Task<IActionResult> GetMyFollowers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _mediator.Send(new GetMyFollowersQuery(new PaginationParams(page, pageSize)));
        return ToActionResult(result);
    }

    [HttpPost("following/{slug}")]
    public async Task<IActionResult> FollowUser(string slug)
    {
        var result = await _mediator.Send(new FollowUserCommand(slug));
        return ToNoContentResult(result);
    }

    [HttpDelete("following/{slug}")]
    public async Task<IActionResult> UnfollowUser(string slug)
    {
        var result = await _mediator.Send(new UnfollowUserCommand(slug));
        return ToNoContentResult(result);
    }

    [HttpGet("saved-dishes")]
    public async Task<IActionResult> GetSavedDishes(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _mediator.Send(new GetSavedDishesQuery(new PaginationParams(page, pageSize)));
        return ToActionResult(result);
    }

    [HttpPost("saved-dishes/{dishSlug}")]
    [PublicAccountWrite]
    public async Task<IActionResult> SaveDish(string dishSlug)
    {
        var result = await _mediator.Send(new SaveDishCommand(dishSlug));
        return ToNoContentResult(result);
    }

    [HttpDelete("saved-dishes/{dishSlug}")]
    [PublicAccountWrite]
    public async Task<IActionResult> UnsaveDish(string dishSlug)
    {
        var result = await _mediator.Send(new UnsaveDishCommand(dishSlug));
        return ToNoContentResult(result);
    }

    [HttpGet("favorite-restaurants")]
    public async Task<IActionResult> GetFavoriteRestaurants(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _mediator.Send(new GetFavoriteRestaurantsQuery(new PaginationParams(page, pageSize)));
        return ToActionResult(result);
    }

    [HttpPost("favorite-restaurants/{restaurantSlug}")]
    [PublicAccountWrite]
    public async Task<IActionResult> FavoriteRestaurant(string restaurantSlug)
    {
        var result = await _mediator.Send(new FavoriteRestaurantCommand(restaurantSlug));
        return ToNoContentResult(result);
    }

    [HttpDelete("favorite-restaurants/{restaurantSlug}")]
    [PublicAccountWrite]
    public async Task<IActionResult> UnfavoriteRestaurant(string restaurantSlug)
    {
        var result = await _mediator.Send(new UnfavoriteRestaurantCommand(restaurantSlug));
        return ToNoContentResult(result);
    }

    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions()
    {
        var result = await _mediator.Send(new GetMySessionsQuery());
        return ToActionResult(result);
    }

    [HttpDelete("sessions/{sessionId:long}")]
    [PublicAccountWrite]
    public async Task<IActionResult> RevokeSession(long sessionId)
    {
        var result = await _mediator.Send(new RevokeSessionCommand(sessionId));
        return ToNoContentResult(result);
    }

    [HttpDelete("sessions")]
    [PublicAccountWrite]
    public async Task<IActionResult> RevokeAllSessions()
    {
        var result = await _mediator.Send(new RevokeAllSessionsCommand());
        return ToNoContentResult(result);
    }

    [HttpGet("reviews")]
    public async Task<IActionResult> GetMyReviews(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _mediator.Send(new GetMyReviewsQuery(new PaginationParams(page, pageSize)));
        return ToActionResult(result);
    }

    [HttpGet("restaurant-tickets")]
    public async Task<IActionResult> GetMyRestaurantTickets()
    {
        var result = await _mediator.Send(new GetMyRestaurantTicketsQuery());
        return ToActionResult(result);
    }

    [HttpGet("notifications")]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _mediator.Send(new GetMyNotificationsQuery(new PaginationParams(page, pageSize)));
        return ToActionResult(result);
    }

    [HttpGet("notifications/unread-count")]
    public async Task<IActionResult> GetUnreadNotificationCount()
    {
        var result = await _mediator.Send(new GetUnreadNotificationCountQuery());
        return ToActionResult(result);
    }

    [HttpGet("notification-settings")]
    public async Task<IActionResult> GetNotificationSettings()
    {
        var result = await _mediator.Send(new GetNotificationSettingsQuery());
        return ToActionResult(result);
    }

    [HttpPut("notification-settings")]
    public async Task<IActionResult> UpdateNotificationSettings([FromBody] UpdateNotificationSettingsCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpPut("notifications/{publicId:guid}/read")]
    public async Task<IActionResult> MarkNotificationRead(Guid publicId)
    {
        var result = await _mediator.Send(new MarkNotificationReadCommand(publicId));
        return ToNoContentResult(result);
    }

    [HttpPut("notifications/read-all")]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        var result = await _mediator.Send(new MarkAllNotificationsReadCommand());
        return ToNoContentResult(result);
    }

    [HttpGet("push-public-key")]
    public IActionResult GetPushPublicKey()
    {
        var key = _configuration["Vapid:PublicKey"] ?? string.Empty;
        return Ok(new { publicKey = key });
    }

    [HttpPost("2fa/enable")]
    [PublicAccountWrite]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Enable2fa()
    {
        var result = await _mediator.Send(new Enable2faCommand());
        return ToNoContentResult(result);
    }

    [HttpPost("2fa/confirm")]
    [PublicAccountWrite]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Confirm2fa([FromBody] Confirm2faCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpPost("2fa/disable/request")]
    [PublicAccountWrite]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> RequestDisable2fa([FromBody] RequestDisable2faCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpPost("2fa/disable")]
    [PublicAccountWrite]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Disable2fa([FromBody] Disable2faCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpPost("delete-account/request")]
    [PublicAccountWrite]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> RequestAccountDeletion([FromBody] RequestAccountDeletionCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpPost("delete-account/confirm")]
    [PublicAccountWrite]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ConfirmAccountDeletion([FromBody] ConfirmAccountDeletionCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpPost("push-subscriptions")]
    public async Task<IActionResult> SavePushSubscription([FromBody] SavePushSubscriptionCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }

    [HttpPut("avatar")]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting("upload")]
    public async Task<IActionResult> UploadAvatar(IFormFile file)
    {
        using var stream = file.OpenReadStream();
        var result = await _mediator.Send(new UploadAvatarCommand(stream, file.FileName));
        return ToActionResult(result);
    }

    [HttpDelete("avatar")]
    public async Task<IActionResult> DeleteAvatar()
    {
        var result = await _mediator.Send(new DeleteAvatarCommand());
        return ToNoContentResult(result);
    }

    [HttpPost("push-subscriptions/unsubscribe")]
    public async Task<IActionResult> RemovePushSubscription([FromBody] RemovePushSubscriptionCommand command)
    {
        var result = await _mediator.Send(command);
        return ToNoContentResult(result);
    }
}
