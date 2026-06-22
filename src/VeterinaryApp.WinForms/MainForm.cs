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
        if (string.Equals(title, "Inicio", StringComparison.Ordinal))
        {
            _contentPanel.Controls.Add(BuildHomeReadme());
            return;
        }

        var label = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font(FontFamily.GenericSansSerif, 18, FontStyle.Bold),
            Text = $"{title}\n\nFuncionalidad pendiente para un próximo slice del MVP."
        };
        _contentPanel.Controls.Add(label);
    }

    private Control BuildHomeReadme()
    {
        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true
        };

        var container = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            Padding = new Padding(0, 0, 24, 24)
        };
        container.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        AddHomeSection(container, CreateTitleLabel("Sistema de Gestión Veterinaria"));
        AddHomeSection(container, CreateBodyLabel("Aplicación de escritorio creada para centralizar la operación diaria de una veterinaria y reducir el manejo manual de la información."));

        AddHomeSection(container, CreateSectionTitle("Propósito del proyecto"));
        AddHomeSection(container, CreateBulletList(
            "Centralizar la gestión de clientes, mascotas, turnos, consultas médicas, ventas y productos.",
            "Mejorar la trazabilidad del historial clínico de cada mascota.",
            "Reducir errores administrativos y agilizar el acceso a la información clínica y comercial."));

        AddHomeSection(container, CreateSectionTitle("Cómo fue construido"));
        AddHomeSection(container, CreateBulletList(
            "Desarrollado con .NET 8 y Windows Forms como aplicación de escritorio.",
            "Arquitectura separada en capas: Domain, Application, Infrastructure y WinForms.",
            "Persistencia local con SQLite y datos demo para facilitar la evaluación funcional."));

        AddHomeSection(container, CreateSectionTitle("Alcance principal"));
        AddHomeSection(container, CreateBulletList(
            "ABM de clientes, mascotas, productos, proveedores y usuarios.",
            "Gestión de turnos, consultas médicas e historial clínico por mascota.",
            "Registro de ventas y control de stock con descuento automático por venta o uso en consulta.",
            "Búsqueda de clientes, mascotas e historial clínico."));

        AddHomeSection(container, CreateSectionTitle("Integrantes"));
        AddHomeSection(container, CreateBulletList(
            "Mateo Ascona",
            "Ariel Luna",
            "Luis Barreto",
            "David Baca",
            "Alan Rusch"));

        AddHomeSection(container, CreateSectionTitle("Notas del proyecto"));
        AddHomeSection(container, CreateBulletList(
            "La aplicación funciona de manera local y no incluye acceso web ni móvil.",
            "No contempla facturación electrónica, integraciones externas ni reportes avanzados.",
            "La base de datos se almacena localmente y se inicializa con datos demo si está vacía."));

        scroll.Controls.Add(container);
        return scroll;
    }

    private static void AddHomeSection(TableLayoutPanel container, Control control)
    {
        container.Controls.Add(control, 0, container.RowCount);
        container.RowCount++;
    }

    private static Label CreateTitleLabel(string text) => new()
    {
        AutoSize = true,
        Margin = new Padding(0, 0, 0, 10),
        Font = new Font(FontFamily.GenericSansSerif, 22, FontStyle.Bold),
        Text = text
    };

    private static Label CreateSectionTitle(string text) => new()
    {
        AutoSize = true,
        Margin = new Padding(0, 18, 0, 6),
        Font = new Font(FontFamily.GenericSansSerif, 13, FontStyle.Bold),
        Text = text
    };

    private static Label CreateBodyLabel(string text) => new()
    {
        AutoSize = true,
        MaximumSize = new Size(1000, 0),
        Margin = new Padding(0, 0, 0, 4),
        Font = new Font(FontFamily.GenericSansSerif, 11),
        Text = text
    };

    private static Label CreateBulletList(params string[] items) => new()
    {
        AutoSize = true,
        MaximumSize = new Size(1000, 0),
        Margin = new Padding(0, 0, 0, 4),
        Font = new Font(FontFamily.GenericSansSerif, 10),
        Text = string.Join(Environment.NewLine, items.Select(item => $"• {item}"))
    };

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
