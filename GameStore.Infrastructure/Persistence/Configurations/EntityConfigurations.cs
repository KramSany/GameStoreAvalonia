using GameStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameStore.Infrastructure.Persistence.Configurations;

internal sealed class GameConfiguration : IEntityTypeConfiguration<Game>
{
    public void Configure(EntityTypeBuilder<Game> builder)
    {
        builder.ToTable("Games");

        builder.HasKey(game => game.Id);

        builder.Property(game => game.Name)
            .HasMaxLength(Game.MaxNameLength)
            .IsRequired();

        builder.Property(game => game.Genre)
            .HasMaxLength(Game.MaxGenreLength)
            .IsRequired();

        builder.Property(game => game.Description)
            .HasMaxLength(Game.MaxDescriptionLength);

        builder.Property(game => game.Price)
            .HasConversion(MoneyConverter.Instance)
            .IsRequired();

        builder.Property(game => game.IsActive).IsRequired();

        builder.Property(game => game.CreatedAtUtc).IsRequired();

        builder.HasIndex(game => game.Name);
        builder.HasIndex(game => new { game.IsActive, game.Name });
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(user => user.Id);

        builder.Property(user => user.Username)
            .HasMaxLength(User.MaxUsernameLength)
            .IsRequired();

        // Логин уникален: дубликаты отсекаются на уровне БД, а не только проверкой в коде.
        builder.HasIndex(user => user.Username).IsUnique();

        builder.Property(user => user.PasswordHash)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(user => user.Role)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(user => user.CreatedAtUtc).IsRequired();
    }
}

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");

        builder.HasKey(order => order.Id);

        // Guid генерируется в домене, БД не должна его подменять.
        builder.Property(order => order.Id).ValueGeneratedNever();

        builder.Property(order => order.UserId).IsRequired();

        builder.Property(order => order.Status)
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(order => order.CreatedAtUtc).IsRequired();

        builder.Property(order => order.Currency)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(order => order.PaymentProvider).HasMaxLength(50);

        builder.Property(order => order.ProviderPaymentId).HasMaxLength(100);

        builder.Property(order => order.FailureReason).HasMaxLength(500);

        // Вычисляемые свойства не должны попадать в схему.
        builder.Ignore(order => order.TotalAmount);
        builder.Ignore(order => order.CanBePaid);

        builder.HasMany(order => order.Items)
            .WithOne()
            .HasForeignKey(item => item.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(order => order.Items)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Один платёж провайдера = один заказ.
        builder.HasIndex(order => new { order.PaymentProvider, order.ProviderPaymentId }).IsUnique();
        builder.HasIndex(order => new { order.UserId, order.CreatedAtUtc });
    }
}

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");

        builder.HasKey(item => item.Id);

        builder.Property(item => item.GameName)
            .HasMaxLength(Game.MaxNameLength)
            .IsRequired();

        builder.Property(item => item.UnitPrice)
            .HasConversion(MoneyConverter.Instance)
            .IsRequired();

        builder.Property(item => item.Quantity).IsRequired();

        builder.Ignore(item => item.TotalPrice);

        builder.HasIndex(item => item.GameId);
    }
}
