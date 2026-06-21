using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Consultations;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Pets;
using VeterinaryApp.WinForms.Consultations;

namespace VeterinaryApp.WinForms.Pets;

public sealed class PetListControl : UserControl
{
    private readonly PetService _petService;
    private readonly ClientService _clientService;
    private readonly ConsultationService _consultationService;
    private readonly ProductService _productService;
    private readonly bool _canSave;
    private readonly bool _canOpenClinicalHistory;
    private readonly bool _canSaveConsultations;
    private readonly TextBox _searchTextBox = new() { Width = 260 };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };

    public PetListControl(PetService petService, ClientService clientService, ConsultationService consultationService, ProductService productService, ICurrentSession session, IPermissionService permissions)
    {
        _petService = petService;
        _clientService = clientService;
        _consultationService = consultationService;
        _productService = productService;
        var role = session.User?.Role;
        _canSave = role is not null && permissions.CanMutatePets(role);
        _canOpenClinicalHistory = role is not null && permissions.CanAccess(role, Features.Consultations);
        _canSaveConsultations = role is not null && permissions.CanMutateConsultations(role);
        Dock = DockStyle.Fill;

        ConfigurarColumnas();

        var searchButton = new Button { Text = "Buscar", Width = 90 };
        var newButton = new Button { Text = "Nueva mascota", Width = 110, Enabled = _canSave };
        var editButton = new Button { Text = _canSave ? "Editar" : "Ver", Width = 90 };
        var clinicalHistoryButton = new Button { Text = "Historia clínica", Width = 130 };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(0, 0, 0, 8) };
        top.Controls.AddRange([new Label { Text = "Mascota o cliente", AutoSize = true, Anchor = AnchorStyles.Left }, _searchTextBox, searchButton, newButton, editButton]);
        if (_canOpenClinicalHistory)
        {
            top.Controls.Add(clinicalHistoryButton);
        }

        Controls.Add(_grid);
        Controls.Add(top);

        searchButton.Click += async (_, _) => await LoadAsync();
        newButton.Click += async (_, _) => await OpenDetailAsync(null);
        editButton.Click += async (_, _) => await OpenSelectedAsync();
        clinicalHistoryButton.Click += (_, _) => OpenSelectedHistory();
        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _grid.DataSource = (await _petService.SearchAsync(_searchTextBox.Text)).ToList();
    }

    private async Task OpenSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not PetSummary selected)
        {
            return;
        }

        await OpenDetailAsync(selected.Id);
    }

    private async Task OpenDetailAsync(int? id)
    {
        using var form = new PetDetailForm(_petService, _clientService, id, _canSave);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadAsync();
        }
    }

    private void OpenSelectedHistory()
    {
        if (_grid.CurrentRow?.DataBoundItem is not PetSummary selected)
        {
            return;
        }

        using var form = new PetClinicalHistoryForm(_consultationService, _petService, _productService, selected, _canSaveConsultations);
        form.ShowDialog(this);
    }

    private void ConfigurarColumnas()
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PetSummary.Name),
            HeaderText = "Nombre",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PetSummary.Species),
            HeaderText = "Especie",
            Width = 120
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PetSummary.Breed),
            HeaderText = "Raza",
            Width = 130
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PetSummary.ClientName),
            HeaderText = "Cliente responsable",
            Width = 180
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PetSummary.SexDisplay),
            HeaderText = "Sexo",
            Width = 90
        });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            DataPropertyName = nameof(PetSummary.IsActive),
            HeaderText = "Activo",
            Width = 70
        });
    }
}
