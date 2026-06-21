using VeterinaryApp.Application.Products;

namespace VeterinaryApp.WinForms.Products;

public sealed class ProductDetailForm : Form
{
    private readonly ProductService _productService;
    private readonly int? _productId;
    private readonly bool _canSave;
    private readonly TextBox _descriptionTextBox = new() { Width = 280 };
    private readonly ComboBox _typeComboBox = new() { Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _supplierComboBox = new() { Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _costPriceBox = new() { Width = 120, DecimalPlaces = 2, Maximum = 99999999, Minimum = 0 };
    private readonly NumericUpDown _salePriceBox = new() { Width = 120, DecimalPlaces = 2, Maximum = 99999999, Minimum = 0 };
    private readonly NumericUpDown _currentStockBox = new() { Width = 120, Maximum = 1000000, Minimum = 0 };
    private readonly NumericUpDown _minimumStockBox = new() { Width = 120, Maximum = 1000000, Minimum = 0 };
    private readonly CheckBox _isActiveCheckBox = new() { Text = "Activo", AutoSize = true, Checked = true };
    private readonly Label _lowStockLabel = new() { AutoSize = true, Font = new Font(FontFamily.GenericSansSerif, 9, FontStyle.Bold) };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };

    public ProductDetailForm(ProductService productService, int? productId, bool canSave)
    {
        _productService = productService;
        _productId = productId;
        _canSave = canSave;

        Text = productId.HasValue ? (canSave ? "Editar producto" : "Ver producto") : "Nuevo producto";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(460, 390);

        var saveButton = new Button { Text = "Guardar", Width = 90, Enabled = canSave };
        var cancelButton = new Button { Text = canSave ? "Cancelar" : "Cerrar", Width = 90, DialogResult = DialogResult.Cancel };
        AcceptButton = saveButton;
        CancelButton = cancelButton;

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 10 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(panel, 0, "Descripción", _descriptionTextBox);
        AddRow(panel, 1, "Tipo", _typeComboBox);
        AddRow(panel, 2, "Proveedor", _supplierComboBox);
        AddRow(panel, 3, "Precio costo", _costPriceBox);
        AddRow(panel, 4, "Precio venta", _salePriceBox);
        AddRow(panel, 5, "Stock actual", _currentStockBox);
        AddRow(panel, 6, "Stock mínimo", _minimumStockBox);
        AddRow(panel, 7, "Estado", _isActiveCheckBox);
        AddRow(panel, 8, "Stock", _lowStockLabel);
        panel.Controls.Add(_messageLabel, 0, 9);
        panel.SetColumnSpan(_messageLabel, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        buttons.Controls.AddRange([cancelButton, saveButton]);
        Controls.Add(panel);
        Controls.Add(buttons);

        _currentStockBox.ValueChanged += (_, _) => UpdateLowStockState();
        _minimumStockBox.ValueChanged += (_, _) => UpdateLowStockState();
        saveButton.Click += async (_, _) => await SaveAsync();
        Load += async (_, _) => await LoadAsync();

        SetReadOnly(!canSave);
    }

    private async Task LoadAsync()
    {
        _typeComboBox.DataSource = (await _productService.ListTypesAsync()).ToList();
        _typeComboBox.DisplayMember = nameof(ProductLookupItem.Description);
        _typeComboBox.ValueMember = nameof(ProductLookupItem.Id);
        _supplierComboBox.DataSource = (await _productService.ListSuppliersAsync()).ToList();
        _supplierComboBox.DisplayMember = nameof(SupplierLookupItem.Name);
        _supplierComboBox.ValueMember = nameof(SupplierLookupItem.Id);

        if (_productId is not null)
        {
            var product = await _productService.GetAsync(_productId.Value);
            if (product is null)
            {
                _messageLabel.Text = "No se encontró el producto.";
                return;
            }

            _descriptionTextBox.Text = product.Description;
            _typeComboBox.SelectedValue = product.ProductTypeId;
            _supplierComboBox.SelectedValue = product.SupplierId;
            _costPriceBox.Value = product.CostPrice;
            _salePriceBox.Value = product.SalePrice;
            _currentStockBox.Value = product.CurrentStock;
            _minimumStockBox.Value = product.MinimumStock;
            _isActiveCheckBox.Checked = product.IsActive;
        }

        UpdateLowStockState();
    }

    private async Task SaveAsync()
    {
        _messageLabel.Text = string.Empty;
        if (string.IsNullOrWhiteSpace(_descriptionTextBox.Text))
        {
            _messageLabel.Text = "La descripción del producto es obligatoria.";
            return;
        }

        if (_typeComboBox.SelectedValue is not int typeId || _supplierComboBox.SelectedValue is not int supplierId)
        {
            _messageLabel.Text = "Debe seleccionar tipo y proveedor activos.";
            return;
        }

        var result = await _productService.SaveProductAsync(new SaveProductRequest(
            _productId,
            _descriptionTextBox.Text,
            typeId,
            supplierId,
            _costPriceBox.Value,
            _salePriceBox.Value,
            (int)_currentStockBox.Value,
            (int)_minimumStockBox.Value,
            _isActiveCheckBox.Checked));

        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void UpdateLowStockState()
    {
        var isLow = _currentStockBox.Value <= _minimumStockBox.Value;
        _lowStockLabel.Text = isLow ? "Bajo stock" : "Stock suficiente";
        _lowStockLabel.ForeColor = isLow ? Color.Firebrick : Color.DarkGreen;
    }

    private void SetReadOnly(bool readOnly)
    {
        _descriptionTextBox.ReadOnly = readOnly;
        _typeComboBox.Enabled = !readOnly;
        _supplierComboBox.Enabled = !readOnly;
        _costPriceBox.ReadOnly = readOnly;
        _salePriceBox.ReadOnly = readOnly;
        _currentStockBox.ReadOnly = readOnly;
        _minimumStockBox.ReadOnly = readOnly;
        _isActiveCheckBox.Enabled = !readOnly;
    }

    private static void AddRow(TableLayoutPanel panel, int row, string label, Control control)
    {
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        panel.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        panel.Controls.Add(control, 1, row);
    }
}
