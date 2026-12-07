using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Storage;

namespace Pufzi.Services.Messaging;

public sealed class ChatCustomerSearchService : IChatCustomerSearchService
{
    private readonly PufziDbContext _dbContext;
    private readonly IChatAccessService _chatAccessService;
    private readonly IBlobStorageService _blobStorage;

    public ChatCustomerSearchService(
        PufziDbContext dbContext,
        IChatAccessService chatAccessService,
        IBlobStorageService blobStorage)
    {
        _dbContext = dbContext;
        _chatAccessService = chatAccessService;
        _blobStorage = blobStorage;
    }

    public async Task<ChatCustomerSearchResponse> SearchCustomersAsync(
        ChatActorContext actor,
        SearchChatCustomersRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

        var membership =
            await _chatAccessService.RequireBusinessMembershipAsync(
                actor,
                cancellationToken);

        var businessId = membership.BusinessId;
        var nowUtc = DateTime.UtcNow;

        var businessBookings = _dbContext.Bookings
            .AsNoTracking()
            .Where(x => x.BusinessId == businessId);

        var eligibleBookings = businessBookings
            .Where(x =>
                x.Status == BookingStatus.Pending ||
                x.Status == BookingStatus.Confirmed ||
                x.Status == BookingStatus.Completed);

        var customerConversations = _dbContext.Conversations
            .AsNoTracking()
            .Where(x =>
                x.BusinessId == businessId &&
                x.Type == ConversationType.CustomerBusiness &&
                x.CustomerUserId != null);

        var customers = _dbContext.Users
            .AsNoTracking()
            .Where(user =>
                user.Id != actor.UserId &&
                user.IsActive &&
                user.EmailConfirmed &&
                (
                    eligibleBookings.Any(booking =>
                        booking.UserId == user.Id) ||
                    customerConversations.Any(conversation =>
                        conversation.CustomerUserId == user.Id)
                ));

        if (request.OnlyWithoutConversation)
        {
            customers = customers.Where(user =>
                !customerConversations.Any(conversation =>
                    conversation.CustomerUserId == user.Id));
        }

        var search = request.Search?.Trim();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = CreateSearchPattern(search);

            customers = customers.Where(user =>
                EF.Functions.ILike(
                    user.FirstName + " " + user.LastName,
                    pattern,
                    "\\") ||
                EF.Functions.ILike(
                    user.LastName + " " + user.FirstName,
                    pattern,
                    "\\"));
        }

        var totalCount = await customers.CountAsync(
            cancellationToken);

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)request.PageSize);

        var pageItems = await customers
            .OrderBy(x => x.FirstName)
            .ThenBy(x => x.LastName)
            .ThenBy(x => x.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(user => new
            {
                UserId = user.Id,

                user.FirstName,

                user.LastName,

                user.ProfileImageBlobName,

                ConversationId = customerConversations
                    .Where(conversation =>
                        conversation.CustomerUserId == user.Id)
                    .Select(conversation =>
                        (Guid?)conversation.Id)
                    .FirstOrDefault(),

                HasEligibleBooking = eligibleBookings
                    .Any(booking =>
                        booking.UserId == user.Id),

                HasActiveBooking = businessBookings
                    .Any(booking =>
                        booking.UserId == user.Id &&
                        (
                            booking.Status == BookingStatus.Pending ||
                            booking.Status == BookingStatus.Confirmed
                        )),

                HasCompletedBooking = businessBookings
                    .Any(booking =>
                        booking.UserId == user.Id &&
                        booking.Status == BookingStatus.Completed),

                LastCompletedBookingAt = businessBookings
                    .Where(booking =>
                        booking.UserId == user.Id &&
                        booking.Status == BookingStatus.Completed)
                    .SelectMany(booking => booking.Appointments)
                    .Max(appointment =>
                        (DateTime?)appointment.EndAt),

                NextBookingAt = businessBookings
                    .Where(booking =>
                        booking.UserId == user.Id &&
                        booking.Status == BookingStatus.Confirmed)
                    .SelectMany(booking => booking.Appointments)
                    .Where(appointment =>
                        appointment.StartAt >= nowUtc)
                    .Min(appointment =>
                        (DateTime?)appointment.StartAt)
            })
            .ToListAsync(cancellationToken);

        var items = pageItems
            .Select(item => new ChatCustomerResponse
            {
                UserId = item.UserId,

                DisplayName =
                    $"{item.FirstName} {item.LastName}".Trim(),

                AvatarUrl =
                    ResolveAvatarUrl(item.ProfileImageBlobName),

                ConversationId = item.ConversationId,

                HasConversation =
                    item.ConversationId.HasValue,

                CanStartConversation =
                    !item.ConversationId.HasValue &&
                    item.HasEligibleBooking,

                HasActiveBooking =
                    item.HasActiveBooking,

                HasCompletedBooking =
                    item.HasCompletedBooking,

                LastCompletedBookingAt =
                    item.LastCompletedBookingAt,

                NextBookingAt =
                    item.NextBookingAt
            })
            .ToArray();

        await transaction.CommitAsync(cancellationToken);

        return new ChatCustomerSearchResponse
        {
            BusinessId = businessId,
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
            TotalPages = totalPages,
            HasNextPage = request.Page < totalPages,
            HasPreviousPage = request.Page > 1
        };
    }

    private string? ResolveAvatarUrl(string? blobName)
    {
        return string.IsNullOrWhiteSpace(blobName)
            ? null
            : _blobStorage.GetPublicUrl(blobName);
    }

    private static void ValidateRequest(
        SearchChatCustomersRequest request)
    {
        if (request.Page < 1 ||
            request.Page > 1_000_000)
        {
            throw new ArgumentException(
                "Numărul paginii este invalid.",
                nameof(request));
        }

        if (request.PageSize < 1 ||
            request.PageSize > 100)
        {
            throw new ArgumentException(
                "Dimensiunea paginii trebuie să fie între 1 și 100.",
                nameof(request));
        }

        if (request.Search is { Length: > 100 })
        {
            throw new ArgumentException(
                "Textul de căutare depășește lungimea maximă permisă.",
                nameof(request));
        }
    }

    private static string CreateSearchPattern(string search)
    {
        var escapedSearch = search
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_");

        return $"%{escapedSearch}%";
    }
}