using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Appointments;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Consultations;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Sales;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Application.Users;
using VeterinaryApp.Infrastructure.Appointments;
using VeterinaryApp.Infrastructure.Auth;
using VeterinaryApp.Infrastructure.Clients;
using VeterinaryApp.Infrastructure.Consultations;
using VeterinaryApp.Infrastructure.Persistence;
using VeterinaryApp.Infrastructure.Pets;
using VeterinaryApp.Infrastructure.Products;
using VeterinaryApp.Infrastructure.Sales;
using VeterinaryApp.Infrastructure.Users;

namespace VeterinaryApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddVeterinaryInfrastructure(this IServiceCollection services, string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath) ?? AppContext.BaseDirectory);
        services.AddDbContext<VeterinaryDbContext>(options => options.UseSqlite($"Data Source={databasePath}"));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<IPetRepository, PetRepository>();
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<IConsultationRepository, ConsultationRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ISaleRepository, SaleRepository>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ClientService>();
        services.AddScoped<PetService>();
        services.AddScoped<AppointmentService>();
        services.AddScoped<ConsultationService>();
        services.AddScoped<ProductService>();
        services.AddScoped<SaleService>();
        services.AddScoped<UserAdministrationService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddSingleton<ICurrentSession, CurrentSession>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddScoped<SeedData>();
        services.AddScoped<DatabaseInitializer>();
        return services;
    }
}
