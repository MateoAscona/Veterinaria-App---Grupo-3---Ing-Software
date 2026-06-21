using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VeterinaryApp.Infrastructure;
using VeterinaryApp.Infrastructure.Persistence;
using VeterinaryApp.WinForms.Administration;
using VeterinaryApp.WinForms.Appointments;
using VeterinaryApp.WinForms.Clients;
using VeterinaryApp.WinForms.Consultations;
using VeterinaryApp.WinForms.Pets;
using VeterinaryApp.WinForms.Products;
using VeterinaryApp.WinForms.Sales;
using VeterinaryApp.WinForms.Users;

namespace VeterinaryApp.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        using var host = CreateHostBuilder().Build();
        using (var scope = host.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync().GetAwaiter().GetResult();
        }

        RunLoginShell(host.Services);
    }

    private static IHostBuilder CreateHostBuilder() =>
        Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((context, config) =>
            {
                config.SetBasePath(AppContext.BaseDirectory);
                config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: false);
            })
            .ConfigureServices((context, services) =>
            {
                var configuredPath = context.Configuration["Database:Path"] ?? Path.Combine("Data", "veterinary.db");
                var databasePath = Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : Path.Combine(AppContext.BaseDirectory, configuredPath);

                services.AddVeterinaryInfrastructure(databasePath);
                services.AddTransient<LoginForm>();
                services.AddTransient<MainForm>();
                services.AddTransient<AdministrationControl>();
                services.AddTransient<AppointmentListControl>();
                services.AddTransient<ClientListControl>();
                services.AddTransient<ConsultationListControl>();
                services.AddTransient<PetListControl>();
                services.AddTransient<ProductListControl>();
                services.AddTransient<SalesListControl>();
                services.AddTransient<UserListControl>();
            });

    private static void RunLoginShell(IServiceProvider services)
    {
        while (true)
        {
            using var loginScope = services.CreateScope();
            using var loginForm = loginScope.ServiceProvider.GetRequiredService<LoginForm>();
            if (loginForm.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            using var shellScope = services.CreateScope();
            using var mainForm = shellScope.ServiceProvider.GetRequiredService<MainForm>();
            var result = mainForm.ShowDialog();
            if (result != DialogResult.Retry)
            {
                return;
            }
        }
    }
}
