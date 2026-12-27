using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Shared.Contracts;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Services;

namespace OrganicOption.Application;

public static class DependencyInjection
{
    /// <summary>Mediator, handlers, validators, mappers and application services (reference: AddApplication).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddMediator(assembly);

        // Auto-register BaseMapper<,> implementations as IMapper<,> (reference pattern).
        foreach (var type in assembly.GetTypes().Where(t => t is { IsAbstract: false, BaseType.IsGenericType: true }
                                                             && t.BaseType.GetGenericTypeDefinition() == typeof(BaseMapper<,>)))
        {
            var mapperInterface = type.GetInterfaces().First(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMapper<,>));
            services.AddScoped(mapperInterface, type);
        }

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ICoreService, CoreService>();
        services.AddScoped<IPlatformSettings, PlatformSettingsService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<NotificationDelivery>();
        services.AddScoped<IWalletLedger, WalletLedger>();
        services.AddScoped<IAgreements, Agreements>();
        services.AddScoped<ApplicationLogic.ComplaintLogic.IComplaintSettlement, ApplicationLogic.ComplaintLogic.ComplaintSettlement>();
        services.AddScoped<ITransactionRunner, TransactionRunner>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IOrderWorkflow, OrderWorkflow>();
        services.AddScoped<ApplicationLogic.PaymentLogic.IGatewayPayments, ApplicationLogic.PaymentLogic.GatewayPayments>();
        services.AddScoped<IDeliveryChargeService, DeliveryChargeService>();
        services.AddScoped<IDispatchService, DispatchService>();
        services.AddScoped<ApplicationLogic.DeliveryLogic.DeliveryConfirmer>();
        services.AddScoped<ApplicationLogic.OrderLogic.GoodsReceiver>();
        services.AddScoped<ApplicationLogic.DeliveryLogic.ProofPhotos>();
        services.AddScoped<ApplicationLogic.OrderRequestLogic.RequestOrderMaker>();
        services.AddScoped<IAccountEmailService, AccountEmailService>();
        services.AddScoped<ISmsOutbox, SmsOutbox>();
        services.AddScoped<IPhoneCodes, PhoneCodes>();
        services.AddScoped<ApplicationLogic.SupportLogic.ISupportDesk, ApplicationLogic.SupportLogic.SupportDesk>();
        services.AddSingleton<OrganicOption.Shared.Localization.IErrorMessageLocalizer, Common.BanglaErrorMessages>();

        return services;
    }
}
