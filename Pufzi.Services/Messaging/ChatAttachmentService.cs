using Pufzi.Data.Database;
using Pufzi.Infrastructure.Antivirus;
using Pufzi.Infrastructure.Storage;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatAttachmentService : IChatAttachmentService
{
    private readonly PufziDbContext _dbContext;

    private readonly IChatAccessService _chatAccessService;

    private readonly IChatMembershipService _chatMembershipService;

    private readonly IPrivateBlobStorageService _privateBlobStorage;

    private readonly IAntivirusScanner _antivirusScanner;

    public ChatAttachmentService(
        PufziDbContext dbContext,
        IChatAccessService chatAccessService,
        IChatMembershipService chatMembershipService,
        IPrivateBlobStorageService privateBlobStorage,
        IAntivirusScanner antivirusScanner)
    {
        _dbContext = dbContext;

        _chatAccessService = chatAccessService;

        _chatMembershipService = chatMembershipService;

        _privateBlobStorage = privateBlobStorage;

        _antivirusScanner = antivirusScanner;
    }
}