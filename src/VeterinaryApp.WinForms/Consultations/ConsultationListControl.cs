using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Consultations;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Security;

namespace VeterinaryApp.WinForms.Consultations;

public sealed class ConsultationListControl : UserControl
{
    private readonly ConsultationService _consultationService;
    private readonly PetService _petService;
    private readonly ProductService _productService;
    private readonly bool _canSave;
    private readonly TextBox _searchTextBox = new() { Width = 260 };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };

    public ConsultationListControl(ConsultationService consultationService, PetService petService, ProductService productService, ICurrentSession session, IPermissionService permissions)
    {
        _consultationService = consultationService;
        _petService = petService;
        _productService = productService;
        _canSave = session.User is not null && permissions.CanMutateConsultations(session.User.Role);
        Dock = DockStyle.Fill;

        ConsultationGridSupport.ConfigureColumns(_grid);

        var searchButton = new Button { Text = "Buscar", Width = 90 };
        var newButton = new Button { Text = "Nueva consulta", Width = 120, Enabled = _canSave };
        var editButton = new Button { Text = _canSave ? "Editar" : "Ver", Width = 90 };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(0, 0, 0, 8) };
        top.Controls.AddRange([new Label { Text = "Mascota, cliente, profesional o nota", AutoSize = true, Anchor = AnchorStyles.Left }, _searchTextBox, searchButton, newButton, editButton]);

        Controls.Add(_grid);
        Controls.Add(top);

        searchButton.Click += async (_, _) => await LoadAsync();
        newButton.Click += async (_, _) => await OpenDetailAsync(null);
        editButton.Click += async (_, _) => await OpenSelectedAsync();
        _grid.CellDoubleClick += async (_, _) => await OpenSelectedAsync();
        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _grid.DataSource = ConsultationGridSupport.CreateRows(await _consultationService.SearchAsync(_searchTextBox.Text));
    }

    private async Task OpenSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not ConsultationGridRow selected)
        {
            return;
        }

        await OpenDetailAsync(selected.Id);
    }

    private async Task OpenDetailAsync(int? id)
    {
        using var form = new ConsultationDetailForm(_consultationService, _petService, _productService, id, _canSave);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadAsync();
        }
    }
}
