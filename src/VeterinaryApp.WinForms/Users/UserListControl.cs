using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Application.Users;

namespace VeterinaryApp.WinForms.Users;

public sealed class UserListControl : UserControl
{
    private readonly UserAdministrationService _userAdministrationService;
    private readonly bool _canManageUsers;
    private readonly TextBox _searchTextBox = new() { Width = 260 };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false
    };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };

    public UserListControl(UserAdministrationService userAdministrationService, ICurrentSession session, IPermissionService permissions)
    {
        _userAdministrationService = userAdministrationService;
        _canManageUsers = permissions.CanManageUsers(session.User);
        Dock = DockStyle.Fill;

        ConfigureColumns();

        var searchButton = new Button { Text = "Buscar", Width = 90 };
        var newButton = new Button { Text = "Nuevo usuario", Width = 110, Enabled = _canManageUsers };
        var editButton = new Button { Text = "Editar", Width = 90, Enabled = _canManageUsers };

        var tools = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            Height = 42,
            AutoSize = true,
            WrapContents = true,
            Margin = Padding.Empty
        };
        tools.Controls.AddRange([
            new Label { Text = "Usuario o nombre", AutoSize = true, Anchor = AnchorStyles.Left },
            _searchTextBox,
            searchButton,
            newButton,
            editButton]);

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 8),
            ColumnCount = 1,
            RowCount = 2
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.Controls.Add(tools, 0, 0);
        top.Controls.Add(_messageLabel, 0, 1);

        Controls.Add(_grid);
        Controls.Add(top);

        searchButton.Click += async (_, _) => await LoadAsync();
        _searchTextBox.KeyDown += async (_, eventArgs) =>
        {
            if (eventArgs.KeyCode == Keys.Enter)
            {
                eventArgs.SuppressKeyPress = true;
                await LoadAsync();
            }
        };
        newButton.Click += async (_, _) => await OpenDetailAsync(null);
        editButton.Click += async (_, _) => await OpenSelectedAsync();
        _grid.CellDoubleClick += async (_, _) => await OpenSelectedAsync();
        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _messageLabel.Text = string.Empty;
        if (!_canManageUsers)
        {
            _grid.DataSource = Array.Empty<UserSummary>();
            _messageLabel.Text = "Solo el administrador raíz puede administrar usuarios.";
            return;
        }

        _grid.DataSource = (await _userAdministrationService.SearchAsync(NormalizeTerm(_searchTextBox.Text))).ToList();
    }

    private async Task OpenSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not UserSummary selected)
        {
            return;
        }

        await OpenDetailAsync(selected.Id);
    }

    private async Task OpenDetailAsync(int? id)
    {
        if (!_canManageUsers)
        {
            return;
        }

        using var form = new UserDetailForm(_userAdministrationService, id);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadAsync();
        }
    }

    private void ConfigureColumns()
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(UserSummary.Username),
            HeaderText = "Usuario",
            Width = 130
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(UserSummary.DisplayName),
            HeaderText = "Nombre",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(UserSummary.Role),
            HeaderText = "Rol",
            Width = 120
        });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            DataPropertyName = nameof(UserSummary.IsActive),
            HeaderText = "Activo",
            Width = 70
        });
    }

    private static string? NormalizeTerm(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
