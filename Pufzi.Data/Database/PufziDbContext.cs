using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Data.Database;

public class PufziDbContext : DbContext
{
    public PufziDbContext(DbContextOptions<PufziDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => 
        Set<User>();

    public DbSet<RefreshToken> RefreshTokens =>
        Set<RefreshToken>();

    public DbSet<UserToken> UserTokens => 
        Set<UserToken>();

    public DbSet<ExternalLogin> ExternalLogins => 
        Set<ExternalLogin>();

    public DbSet<Business> Businesses => Set<Business>();

    public DbSet<BusinessMembership> BusinessMemberships =>
        Set<BusinessMembership>();

    public DbSet<BusinessWorkingHour> BusinessWorkingHours =>
        Set<BusinessWorkingHour>();

    public DbSet<EmployeeWorkingHour> EmployeeWorkingHours =>
        Set<EmployeeWorkingHour>();

    public DbSet<BusinessScheduleException> BusinessScheduleExceptions =>
        Set<BusinessScheduleException>();

    public DbSet<EmployeeLeaveBalance> EmployeeLeaveBalances =>
        Set<EmployeeLeaveBalance>();

    public DbSet<LeaveRequest> LeaveRequests =>
        Set<LeaveRequest>();

    public DbSet<LeaveRequestBalanceUsage> LeaveRequestBalanceUsages =>
        Set<LeaveRequestBalanceUsage>();

    public DbSet<BusinessInvitation> BusinessInvitations =>
        Set<BusinessInvitation>();

    public DbSet<BusinessImage> BusinessImages =>
        Set<BusinessImage>();

    public DbSet<AnimalSpecies> AnimalSpecies => 
        Set<AnimalSpecies>();

    public DbSet<AnimalBreed> AnimalBreeds =>
        Set<AnimalBreed>();

    public DbSet<Pet> Pets =>
        Set<Pet>();

    public DbSet<PetImage> PetImages =>
        Set<PetImage>();

    public DbSet<ServicePackage> ServicePackages =>
        Set<ServicePackage>();

    public DbSet<ServicePackageAnimalSpecies> ServicePackageAnimalSpecies =>
        Set<ServicePackageAnimalSpecies>();

    public DbSet<ServicePackageEmployee> ServicePackageEmployees =>
        Set<ServicePackageEmployee>();

    public DbSet<ServicePackageItem> ServicePackageItems =>
        Set<ServicePackageItem>();

    public DbSet<ServicePackageItemOption> ServicePackageItemOptions =>
        Set<ServicePackageItemOption>();

    public DbSet<ServicePackageItemVariant> ServicePackageItemVariants =>
        Set<ServicePackageItemVariant>();

    public DbSet<Booking> Bookings =>
        Set<Booking>();

    public DbSet<Appointment> Appointments =>
        Set<Appointment>();

    public DbSet<AppointmentService> AppointmentServices =>
        Set<AppointmentService>();

    public DbSet<AppointmentServiceVariant> AppointmentServiceVariants =>
        Set<AppointmentServiceVariant>();

    public DbSet<BookingChangeRequest> BookingChangeRequests =>
        Set<BookingChangeRequest>();

    public DbSet<BookingChangeAppointment> BookingChangeAppointments =>
        Set<BookingChangeAppointment>();

    public DbSet<BookingHistory> BookingHistories =>
        Set<BookingHistory>();

    public DbSet<AppointmentSlot> AppointmentSlots =>
        Set<AppointmentSlot>();

    public DbSet<BusinessReview> BusinessReviews =>
        Set<BusinessReview>();

    public DbSet<Notification> Notifications =>
        Set<Notification>();

    public DbSet<UserDevice> UserDevices =>
        Set<UserDevice>();

    public DbSet<NotificationPreference> NotificationPreferences =>
        Set<NotificationPreference>();

    public DbSet<NotificationOutbox> NotificationOutbox =>
        Set<NotificationOutbox>();

    public DbSet<NotificationEvent> NotificationEvents =>
        Set<NotificationEvent>();

    public DbSet<NotificationDelivery> NotificationDeliveries =>
        Set<NotificationDelivery>();

    public DbSet<Conversation> Conversations =>
        Set<Conversation>();

    public DbSet<ConversationParticipant> ConversationParticipants =>
        Set<ConversationParticipant>();

    public DbSet<ChatMessage> ChatMessages =>
        Set<ChatMessage>();

    public DbSet<ChatMessageAttachment> ChatMessageAttachments =>
        Set<ChatMessageAttachment>();

    public DbSet<ChatMessageReaction> ChatMessageReactions =>
        Set<ChatMessageReaction>();

    public DbSet<ChatOutbox> ChatOutbox =>
        Set<ChatOutbox>();

    public DbSet<WebPushSubscription> WebPushSubscriptions =>
        Set<WebPushSubscription>();

    public DbSet<WebPushDelivery> WebPushDeliveries =>
        Set<WebPushDelivery>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(PufziDbContext).Assembly);
    }
}