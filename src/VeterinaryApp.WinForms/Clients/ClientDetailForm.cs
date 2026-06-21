using VeterinaryApp.Application.Clients;

namespace VeterinaryApp.WinForms.Clients;

public sealed class ClientDetailForm : Form
{
    private readonly ClientService _clientService;
    private readonly int? _clientId;
    private readonly bool _canSave;
    private readonly TextBox _nameTextBox = new() { Width = 260 };
    private readonly TextBox _documentTextBox = new() { Width = 260 };
    private readonly TextBox _phoneTextBox = new() { Width = 260 };
    private readonly TextBox _emailTextBox = new() { Width = 260 };
    private readonly TextBox _addressTextBox = new() { Width = 260 };
    private readonly TextBox _notesTextBox = new() { Width = 260, Multiline = true, Height = 70 };
    private readonly CheckBox _activeCheckBox = new() { Text = "Activo", Checked = true, AutoSize = true };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };

    public ClientDetailForm(ClientService clientService, int? clientId, bool canSave)
    {
        _clientService = clientService;
        _clientId = clientId;
        _canSave = canSave;
        Text = clientId.HasValue ? "Detalle del cliente" : "Nuevo cliente";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(430, 390);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        Controls.Add(BuildLayout());
        Load += async (_, _) => await LoadClientAsync();
    }

    private Control BuildLayout()
    {
        var saveButton = new Button { Text = "Guardar", Enabled = _canSave, Width = 90 };
        var cancelButton = new Button { Text = "Cerrar", Width = 90 };
        saveButton.Click += async (_, _) => await SaveAsync();
        cancelButton.Click += (_, _) => Close();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 9 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Nombre completo", _nameTextBox);
        AddRow(layout, 1, "DNI", _documentTextBox);
        AddRow(layout, 2, "Teléfono", _phoneTextBox);
        AddRow(layout, 3, "Correo", _emailTextBox);
        AddRow(layout, 4, "Domicilio", _addressTextBox);
        AddRow(layout, 5, "Observaciones", _notesTextBox);
        layout.Controls.Add(_activeCheckBox, 1, 6);
        layout.Controls.Add(_messageLabel, 0, 7);
        layout.SetColumnSpan(_messageLabel, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.AddRange([cancelButton, saveButton]);
        layout.Controls.Add(actions, 1, 8);
        return layout;
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private async Task LoadClientAsync()
    {
        if (!_clientId.HasValue)
        {
            return;
        }

        var client = await _clientService.GetAsync(_clientId.Value);
        if (client is null)
        {
            _messageLabel.Text = "No se encontró el cliente.";
            return;
        }

        _nameTextBox.Text = client.FullName;
        _documentTextBox.Text = client.DocumentNumber;
        _phoneTextBox.Text = client.Phone;
        _emailTextBox.Text = client.Email;
        _addressTextBox.Text = client.Address;
        _notesTextBox.Text = client.Notes;
        _activeCheckBox.Checked = client.IsActive;
    }

    private async Task SaveAsync()
    {
        var result = await _clientService.SaveAsync(new SaveClientRequest(_clientId, _nameTextBox.Text, _documentTextBox.Text, _phoneTextBox.Text, _emailTextBox.Text, _addressTextBox.Text, _notesTextBox.Text, _activeCheckBox.Checked));
        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
