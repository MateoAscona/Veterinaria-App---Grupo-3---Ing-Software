using VeterinaryApp.Application.Users;

namespace VeterinaryApp.WinForms.Users;

public sealed class UserDetailForm : Form
{
    private readonly UserAdministrationService _userAdministrationService;
    private readonly int? _userId;
    private readonly TextBox _usernameTextBox = new() { Width = 280 };
    private readonly TextBox _displayNameTextBox = new() { Width = 280 };
    private readonly ComboBox _roleComboBox = new() { Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _passwordTextBox = new() { Width = 280, UseSystemPasswordChar = true };
    private readonly CheckBox _activeCheckBox = new() { Text = "Activo", AutoSize = true, Checked = true };
    private readonly Label _passwordHintLabel = new() { AutoSize = true, ForeColor = SystemColors.GrayText };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Button _saveButton = new() { Text = "Guardar", Width = 90 };
    private bool _isRootAdmin;

    public UserDetailForm(UserAdministrationService userAdministrationService, int? userId)
    {
        _userAdministrationService = userAdministrationService;
        _userId = userId;
        Text = userId.HasValue ? "Detalle del usuario" : "Nuevo usuario";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, 330);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        _roleComboBox.DisplayMember = nameof(RoleLookupItem.Name);
        _roleComboBox.ValueMember = nameof(RoleLookupItem.Id);
        _passwordHintLabel.Text = userId.HasValue
            ? "Dejar en blanco para mantener la contraseña actual."
            : "La contraseña es obligatoria al crear el usuario.";

        var cancelButton = new Button { Text = "Cerrar", Width = 90, DialogResult = DialogResult.Cancel };
        _saveButton.Click += async (_, _) => await SaveAsync();

        AcceptButton = _saveButton;
        CancelButton = cancelButton;
        Controls.Add(BuildLayout(cancelButton));
        Load += async (_, _) => await LoadAsync();
    }

    private Control BuildLayout(Button cancelButton)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 8 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Usuario", _usernameTextBox);
        AddRow(layout, 1, "Nombre", _displayNameTextBox);
        AddRow(layout, 2, "Rol", _roleComboBox);
        AddRow(layout, 3, "Contraseña", _passwordTextBox);
        layout.Controls.Add(_passwordHintLabel, 1, 4);
        layout.Controls.Add(_activeCheckBox, 1, 5);
        layout.Controls.Add(_messageLabel, 0, 6);
        layout.SetColumnSpan(_messageLabel, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.AddRange([cancelButton, _saveButton]);
        layout.Controls.Add(actions, 1, 7);
        return layout;
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private async Task LoadAsync()
    {
        _messageLabel.Text = string.Empty;
        var roles = (await _userAdministrationService.ListRolesAsync()).ToList();
        _roleComboBox.DataSource = roles;

        if (!_userId.HasValue)
        {
            if (roles.Count > 0)
            {
                _roleComboBox.SelectedIndex = 0;
            }

            ApplyRootAdminRules();
            return;
        }

        var user = await _userAdministrationService.GetAsync(_userId.Value);
        if (user is null)
        {
            _messageLabel.Text = "No se encontró el usuario.";
            SetEditingEnabled(false);
            return;
        }

        _usernameTextBox.Text = user.Username;
        _displayNameTextBox.Text = user.DisplayName;
        _roleComboBox.SelectedValue = user.RoleId;
        _activeCheckBox.Checked = user.IsActive;
        _isRootAdmin = user.IsRootAdmin;
        ApplyRootAdminRules();
    }

    private async Task SaveAsync()
    {
        _messageLabel.Text = string.Empty;
        if (_roleComboBox.SelectedValue is not int roleId)
        {
            _messageLabel.Text = "Debe seleccionar un rol válido.";
            return;
        }

        var result = await _userAdministrationService.SaveAsync(new SaveUserRequest(
            _userId,
            _usernameTextBox.Text,
            _displayNameTextBox.Text,
            roleId,
            _passwordTextBox.Text,
            _activeCheckBox.Checked));

        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void ApplyRootAdminRules()
    {
        _usernameTextBox.ReadOnly = _isRootAdmin;
        _displayNameTextBox.ReadOnly = false;
        _roleComboBox.Enabled = !_isRootAdmin;
        _passwordTextBox.ReadOnly = false;
        _activeCheckBox.Enabled = !_isRootAdmin;
        if (_isRootAdmin)
        {
            _activeCheckBox.Checked = true;
        }
    }

    private void SetEditingEnabled(bool enabled)
    {
        _usernameTextBox.ReadOnly = !enabled;
        _displayNameTextBox.ReadOnly = !enabled;
        _roleComboBox.Enabled = enabled;
        _passwordTextBox.ReadOnly = !enabled;
        _activeCheckBox.Enabled = enabled;
        _saveButton.Enabled = enabled;
    }
}
