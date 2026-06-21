using Microsoft.Extensions.DependencyInjection;
using VeterinaryApp.WinForms.Appointments;
using VeterinaryApp.WinForms.Administration;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.WinForms.Clients;
using VeterinaryApp.WinForms.Consultations;
using VeterinaryApp.WinForms.Pets;
using VeterinaryApp.WinForms.Products;
using VeterinaryApp.WinForms.Sales;
using VeterinaryApp.WinForms.Users;

namespace VeterinaryApp.WinForms;

public sealed class MainForm : Form
{
    private readonly IServiceProvider _services;
    private readonly ICurrentSession _session;
    private readonly IPermissionService _permissions;
    private readonly Panel _contentPanel = new() { Dock = DockStyle.Fill, Padding = new Padding(20) };
    private readonly ToolStripMenuItem _sessionMenuItem = new();

    public MainForm(IServiceProvider services, ICurrentSession session, IPermissionService permissions)
    {
        _services = services;
        _session = session;
        _permissions = permissions;
        Text = "Sistema veterinario";
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(900, 600);

        Controls.Add(_contentPanel);
        Controls.Add(BuildMenu());
        Activated += (_, _) => RefreshSessionDisplay();
        ShowLanding();
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();
        var user = _session.User ?? throw new InvalidOperationException("La ventana principal requiere un usuario autenticado.");
        var role = user.Role;

        menu.Items.Add(BuildFeatureItem("Inicio", Features.Dashboard, ShowLanding));
        menu.Items.Add(BuildFeatureItem("Clientes", Features.Clients, () => ShowControl(_services.GetRequiredService<ClientListControl>())));
        menu.Items.Add(BuildFeatureItem("Mascotas", Features.Pets, () => ShowControl(_services.GetRequiredService<PetListControl>())));
        menu.Items.Add(BuildFeatureItem("Turnos", Features.Appointments, () => ShowControl(_services.GetRequiredService<AppointmentListControl>())));
        menu.Items.Add(BuildFeatureItem("Consultas", Features.Consultations, () => ShowControl(_services.GetRequiredService<ConsultationListControl>())));
        menu.Items.Add(BuildFeatureItem("Ventas", Features.Sales, () => ShowControl(_services.GetRequiredService<SalesListControl>())));
        menu.Items.Add(BuildFeatureItem("Productos", Features.Products, () => ShowControl(_services.GetRequiredService<ProductListControl>())));
        menu.Items.Add(BuildFeatureItem("Administración", Features.Administration, () => ShowControl(_services.GetRequiredService<AdministrationControl>())));
        menu.Items.Add(BuildFeatureItem("Usuarios", Features.UserAdministration, () => ShowControl(_services.GetRequiredService<UserListControl>())));

        foreach (ToolStripMenuItem item in menu.Items.OfType<ToolStripMenuItem>())
        {
            if (item.Tag is string feature)
            {
                item.Visible = _permissions.CanAccess(role, feature)
                    && (!string.Equals(feature, Features.UserAdministration, StringComparison.Ordinal)
                        || _permissions.CanManageUsers(user));
            }
        }

        var logout = new ToolStripMenuItem("Cerrar sesión");
        logout.Click += (_, _) => Logout();
        _sessionMenuItem.DropDownItems.Clear();
        _sessionMenuItem.DropDownItems.Add(logout);
        RefreshSessionDisplay();
        menu.Items.Add(_sessionMenuItem);
        return menu;
    }

    private static ToolStripMenuItem BuildFeatureItem(string text, string feature, Action onClick)
    {
        var item = new ToolStripMenuItem(text) { Tag = feature };
        item.Click += (_, _) => onClick();
        return item;
    }

    private void ShowLanding() => ShowPlaceholder("Inicio");

    private void ShowControl(Control control)
    {
        _contentPanel.Controls.Clear();
        control.Dock = DockStyle.Fill;
        _contentPanel.Controls.Add(control);
    }

    private void ShowPlaceholder(string title)
    {
        _contentPanel.Controls.Clear();
        var label = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font(FontFamily.GenericSansSerif, 18, FontStyle.Bold),
            Text = $"{title}\n\nFuncionalidad pendiente para un próximo slice del MVP."
        };
        _contentPanel.Controls.Add(label);
    }

    private static string ObtenerNombreRol(string role) => role switch
    {
        "Admin" => "Administrador",
        "Receptionist" => "Recepcionista",
        "Veterinarian" => "Veterinario",
        "ReadOnly" => "Solo lectura",
        _ => role
    };

    private void RefreshSessionDisplay()
    {
        if (_session.User is null)
        {
            return;
        }

        _sessionMenuItem.Text = $"{_session.User.DisplayName} ({ObtenerNombreRol(_session.User.Role)})";
    }

    private void Logout()
    {
        _session.SignOut();
        DialogResult = DialogResult.Retry;
        Close();
    }
}
