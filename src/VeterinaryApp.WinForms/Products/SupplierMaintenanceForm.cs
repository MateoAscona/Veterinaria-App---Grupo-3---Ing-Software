using VeterinaryApp.Application.Products;

namespace VeterinaryApp.WinForms.Products;

public sealed class SupplierMaintenanceForm : Form
{
    private readonly ProductService _productService;
    private readonly bool _canSave;
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };
    private readonly TextBox _nameTextBox = new() { Width = 180 };
    private readonly TextBox _phoneTextBox = new() { Width = 120 };
    private readonly TextBox _emailTextBox = new() { Width = 180 };
    private readonly TextBox _addressTextBox = new() { Width = 220 };
    private readonly CheckBox _activeCheckBox = new() { Text = "Activo", Checked = true, AutoSize = true };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };

    public SupplierMaintenanceForm(ProductService productService, bool canSave)
    {
        _productService = productService;
        _canSave = canSave;
        Text = "Proveedores";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(760, 420);

        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(SupplierLookupItem.Name), HeaderText = "Nombre", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(SupplierLookupItem.IsActive), HeaderText = "Activo", Width = 70 });

        var saveButton = new Button { Text = "Guardar", Width = 90, Enabled = canSave };
        var newButton = new Button { Text = "Nuevo", Width = 80, Enabled = canSave };
        var closeButton = new Button { Text = "Cerrar", Width = 90, DialogResult = DialogResult.Cancel };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 110, Padding = new Padding(8), WrapContents = true };
        top.Controls.AddRange([
            new Label { Text = "Nombre", AutoSize = true }, _nameTextBox,
            new Label { Text = "Teléfono", AutoSize = true }, _phoneTextBox,
            new Label { Text = "Correo", AutoSize = true }, _emailTextBox,
            new Label { Text = "Dirección", AutoSize = true }, _addressTextBox,
            _activeCheckBox,
            newButton,
            saveButton,
            closeButton,
            _messageLabel]);

        Controls.Add(_grid);
        Controls.Add(top);
        SetReadOnly(!canSave);
        newButton.Click += (_, _) => ClearSelection();
        saveButton.Click += async (_, _) => await SaveAsync();
        _grid.SelectionChanged += (_, _) => LoadSelected();
        Load += async (_, _) => await LoadAsync();
    }

    private void ClearSelection()
    {
        _grid.ClearSelection();
        _nameTextBox.Clear();
        _phoneTextBox.Clear();
        _emailTextBox.Clear();
        _addressTextBox.Clear();
        _activeCheckBox.Checked = true;
        _messageLabel.Text = string.Empty;
    }

    private async Task LoadAsync()
    {
        _grid.DataSource = (await _productService.ListSuppliersAsync(false)).ToList();
    }

    private void LoadSelected()
    {
        if (_grid.CurrentRow?.DataBoundItem is not SupplierLookupItem selected)
        {
            return;
        }

        _nameTextBox.Text = selected.Name;
        _phoneTextBox.Text = selected.Phone ?? string.Empty;
        _emailTextBox.Text = selected.Email ?? string.Empty;
        _addressTextBox.Text = selected.Address ?? string.Empty;
        _activeCheckBox.Checked = selected.IsActive;
    }

    private async Task SaveAsync()
    {
        if (!_canSave)
        {
            return;
        }

        _messageLabel.Text = string.Empty;
        var id = _grid.SelectedRows.Count > 0 ? (_grid.CurrentRow?.DataBoundItem as SupplierLookupItem)?.Id : null;
        var result = await _productService.SaveSupplierAsync(new SaveSupplierRequest(id, _nameTextBox.Text, _phoneTextBox.Text, _emailTextBox.Text, _addressTextBox.Text, _activeCheckBox.Checked));
        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        await LoadAsync();
    }

    private void SetReadOnly(bool readOnly)
    {
        _nameTextBox.ReadOnly = readOnly;
        _phoneTextBox.ReadOnly = readOnly;
        _emailTextBox.ReadOnly = readOnly;
        _addressTextBox.ReadOnly = readOnly;
        _activeCheckBox.Enabled = !readOnly;
    }
}
