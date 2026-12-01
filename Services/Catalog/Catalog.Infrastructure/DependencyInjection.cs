using Catalog.Application.Abstractions;
using Catalog.Infrastructure.Messaging;
using Catalog.Infrastructure.Persistence;
using Catalog.Infrastructure.Repositories;
using FluentValidation;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Catalog.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<CatalogDbContext>(o => o.UseNpgsql(config.GetConnectionString("Catalog")));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<CatalogDbContext>());
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IInventoryRepository, InventoryRepository>();

        if (!string.Equals(config["RabbitMq:Enabled"], "false", StringComparison.OrdinalIgnoreCase))
        {
            services.AddMassTransit(x =>
            {
                x.AddConsumer<OrderPlacedConsumer>();
                x.UsingRabbitMq((ctx, cfg) =>
                {
                    cfg.Host(config["RabbitMq:Host"] ?? "localhost", config["RabbitMq:VirtualHost"] ?? "/", h =>
                    {
                        h.Username(config["RabbitMq:Username"] ?? "guest");
                        h.Password(config["RabbitMq:Password"] ?? "guest");
                    });

                    cfg.ReceiveEndpoint("catalog.order-placed", e =>
                    {
                        // 5 повторів з наростаючою затримкою; далі повідомлення потрапляє в чергу catalog.order-placed_error
                        e.UseMessageRetry(r =>
                        {
                            r.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(5));
                            r.Ignore<ValidationException>(); // некоректне повідомлення повторювати марно
                        });
                        e.ConfigureConsumer<OrderPlacedConsumer>(ctx);
                    });
                });
            });
        }
        return services;
    }
}
