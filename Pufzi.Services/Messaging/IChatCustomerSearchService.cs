using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public interface IChatCustomerSearchService
{
    Task<ChatCustomerSearchResponse> SearchCustomersAsync(
        ChatActorContext actor,
        SearchChatCustomersRequest request,
        CancellationToken cancellationToken = default);
}