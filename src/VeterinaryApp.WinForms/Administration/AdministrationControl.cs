using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Security;
using VeterinaryApp.WinForms.Products;

namespace VeterinaryApp.WinForms.Administration;

public sealed class AdministrationControl : UserControl
{
    private readonly ProductService _productService;
    private readonly PetService _petService;
    private readonly bool _canSave;

    public AdministrationControl(ProductService productService, PetService petService, ICurrentSession session, IPermissionService permissions)
    {
        _productService = productService;
        _petService = petService;
        _canSave = session.User is not null && permissions.CanMutateProducts(session.User.Role);
        Dock = DockStyle.Fill;

        var titleLabel = new Label
        {
            Text = "Administración",
            AutoSize = true,
            Font = new Font(Font.FontFamily, 20, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 8)
        };

        var descriptionLabel = new Label
        {
            Text = "Accesos rápidos para catálogos secundarios del sistema.",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 12)
        };

        var messageLabel = new Label
        {
            Text = _canSave
                ? ""
                : "Podés consultar los catálogos, pero solo un administrador puede guardar cambios.",
            AutoSize = true,
            ForeColor = Color.Firebrick,
            Margin = new Padding(0, 0, 0, 16)
        };

        var productTypesButton = new Button { Text = "Tipos de producto", Width = 180, Height = 36 };
        var suppliersButton = new Button { Text = "Proveedores", Width = 180, Height = 36 };
        var speciesButton = new Button { Text = "Especies", Width = 180, Height = 36 };
        var breedsButton = new Button { Text = "Razas", Width = 180, Height = 36 };

        var actionsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = Padding.Empty
        };

        actionsPanel.Controls.Add(productTypesButton);
        actionsPanel.Controls.Add(suppliersButton);
        actionsPanel.Controls.Add(speciesButton);
        actionsPanel.Controls.Add(breedsButton);

        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0),
            Margin = Padding.Empty
        };

        layout.Controls.Add(titleLabel);
        layout.Controls.Add(descriptionLabel);
        if (!string.IsNullOrWhiteSpace(messageLabel.Text))
        {
            layout.Controls.Add(messageLabel);
        }

        layout.Controls.Add(actionsPanel);
        Controls.Add(layout);

        productTypesButton.Click += async (_, _) => await OpenProductTypesAsync();
        suppliersButton.Click += async (_, _) => await OpenSuppliersAsync();
        speciesButton.Click += async (_, _) => await OpenSpeciesAsync();
        breedsButton.Click += async (_, _) => await OpenBreedsAsync();
    }

    private Task OpenProductTypesAsync()
    {
        using var form = new ProductTypeMaintenanceForm(_productService, _canSave);
        form.ShowDialog(this);
        return Task.CompletedTask;
    }

    private Task OpenSuppliersAsync()
    {
        using var form = new SupplierMaintenanceForm(_productService, _canSave);
        form.ShowDialog(this);
        return Task.CompletedTask;
    }

    private Task OpenSpeciesAsync()
    {
        using var form = new SpeciesMaintenanceForm(_petService, _canSave);
        form.ShowDialog(this);
        return Task.CompletedTask;
    }

    private Task OpenBreedsAsync()
    {
        using var form = new BreedMaintenanceForm(_petService, _canSave);
        form.ShowDialog(this);
        return Task.CompletedTask;
    }
}
