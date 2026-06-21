using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Application.Auth;

namespace VeterinaryApp.WinForms.Clients;

public sealed class ClientListControl : UserControl
{
    private readonly ClientService _clientService;
    private readonly bool _canSave;
    private readonly TextBox _searchTextBox = new() { Width = 260 };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };

    public ClientListControl(ClientService clientService, ICurrentSession session, IPermissionService permissions)
    {
        _clientService = clientService;
        _canSave = session.User is not null && permissions.CanMutateClients(session.User.Role);
        Dock = DockStyle.Fill;

        ConfigurarColumnas();

        var searchButton = new Button { Text = "Buscar", Width = 90 };
        var newButton = new Button { Text = "Nuevo cliente", Width = 110, Enabled = _canSave };
        var editButton = new Button { Text = _canSave ? "Editar" : "Ver", Width = 90 };

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(0, 0, 0, 8) };
        top.Controls.AddRange([new Label { Text = "Cliente o DNI", AutoSize = true, Anchor = AnchorStyles.Left }, _searchTextBox, searchButton, newButton, editButton]);

        Controls.Add(_grid);
        Controls.Add(top);

        searchButton.Click += async (_, _) => await LoadAsync();
        newButton.Click += async (_, _) => await OpenDetailAsync(null);
        editButton.Click += async (_, _) => await OpenSelectedAsync();
        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _grid.DataSource = (await _clientService.SearchAsync(_searchTextBox.Text)).ToList();
    }

    private async Task OpenSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not ClientSummary selected)
        {
            return;
        }

        await OpenDetailAsync(selected.Id);
    }

    private async Task OpenDetailAsync(int? id)
    {
        using var form = new ClientDetailForm(_clientService, id, _canSave);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadAsync();
        }
    }

    private void ConfigurarColumnas()
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ClientSummary.FullName),
            HeaderText = "Nombre completo",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ClientSummary.DocumentNumber),
            HeaderText = "DNI",
            Width = 120
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ClientSummary.Phone),
            HeaderText = "Teléfono",
            Width = 130
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ClientSummary.Email),
            HeaderText = "Correo",
            Width = 180
        });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            DataPropertyName = nameof(ClientSummary.IsActive),
            HeaderText = "Activo",
            Width = 70
        });
    }
}
