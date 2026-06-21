using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Sales;

namespace VeterinaryApp.WinForms.Sales;

public sealed class SaleDetailForm : Form
{
    private readonly SaleService _saleService;
    private readonly ClientService _clientService;
    private readonly ProductService _productService;
    private readonly int? _saleId;
    private readonly bool _canMutate;
    private readonly bool _canCreate;
    private readonly TextBox _clientSearchTextBox = new() { Width = 220 };
    private readonly Button _clientSearchButton = new() { Text = "Buscar", Width = 90 };
    private readonly ComboBox _clientComboBox = new() { Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _soldAtPicker = new() { Width = 180, Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy HH:mm", ShowUpDown = true };
    private readonly TextBox _productSearchTextBox = new() { Width = 220 };
    private readonly Button _productSearchButton = new() { Text = "Buscar", Width = 90 };
    private readonly ComboBox _productComboBox = new() { Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _productQuantityNumericUpDown = new() { Width = 80, Minimum = 1, Maximum = 100000, Value = 1 };
    private readonly Button _addLineButton = new() { Text = "Agregar", Width = 90 };
    private readonly Button _removeLineButton = new() { Text = "Quitar", Width = 90 };
    private readonly DataGridView _lineGrid = new() { Height = 220, Dock = DockStyle.Top, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false, ReadOnly = true };
    private readonly BindingSource _lineBindingSource = new();
    private readonly List<SaleLineRow> _lineRows = [];
    private readonly Label _totalValueLabel = new() { AutoSize = true, Font = new Font(FontFamily.GenericSansSerif, 10, FontStyle.Bold) };
    private readonly Label _statusValueLabel = new() { AutoSize = true };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Label _noteLabel = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly Button _saveButton;
    private readonly Button _deleteButton;
    private bool _isLoading;

    public SaleDetailForm(SaleService saleService, ClientService clientService, ProductService productService, int? saleId, bool canMutate)
    {
        _saleService = saleService;
        _clientService = clientService;
        _productService = productService;
        _saleId = saleId;
        _canMutate = canMutate;
        _canCreate = canMutate && !saleId.HasValue;
        _saveButton = new Button { Text = "Guardar", Width = 90, Visible = _canCreate, Enabled = _canCreate };
        _deleteButton = new Button { Text = "Eliminar", Width = 90, Visible = saleId.HasValue && canMutate, Enabled = false };

        Text = saleId.HasValue ? (canMutate ? "Detalle de la venta" : "Ver venta") : "Nueva venta";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(720, 700);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        _clientComboBox.DisplayMember = nameof(ClientOption.DisplayText);
        _productComboBox.DisplayMember = nameof(ProductOption.DisplayText);
        _lineBindingSource.DataSource = _lineRows;
        _lineGrid.DataSource = _lineBindingSource;
        ConfigureLineColumns();
        WireEvents();

        AcceptButton = _saveButton.Visible ? _saveButton : null;

        Controls.Add(BuildLayout());
        Load += async (_, _) => await LoadSaleAsync();
    }

    private void WireEvents()
    {
        _clientSearchButton.Click += async (_, _) => await SearchClientsAsync();
        _clientSearchTextBox.KeyDown += async (_, eventArgs) => await SearchOnEnterAsync(eventArgs, () => SearchClientsAsync());
        _productSearchButton.Click += async (_, _) => await SearchProductsAsync();
        _productSearchTextBox.KeyDown += async (_, eventArgs) => await SearchOnEnterAsync(eventArgs, () => SearchProductsAsync());
        _addLineButton.Click += (_, _) => AddSelectedLine();
        _removeLineButton.Click += (_, _) => RemoveSelectedLine();
        _saveButton.Click += async (_, _) => await SaveAsync();
        _deleteButton.Click += async (_, _) => await DeleteAsync();
        _lineGrid.SelectionChanged += (_, _) => UpdateActionsState();
    }

    private Control BuildLayout()
    {
        var closeButton = new Button { Text = "Cerrar", Width = 90, DialogResult = DialogResult.Cancel };
        CancelButton = closeButton;
        _noteLabel.Text = _canCreate
            ? "MVP simple: usa precios actuales del catálogo al guardar. No admite descuentos ni comprobantes."
            : _deleteButton.Visible
                ? "La venta confirmada es de solo lectura. Podés anularla para restaurar stock una sola vez."
                : "Vista de solo lectura para esta venta.";

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 8, AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Cliente", BuildClientSelector());
        AddRow(layout, 1, "Fecha y hora", _soldAtPicker);
        AddRow(layout, 2, "Productos", BuildProductSection());
        AddRow(layout, 3, "Líneas", _lineGrid);
        AddRow(layout, 4, "Total", _totalValueLabel);
        AddRow(layout, 5, "Estado", _statusValueLabel);
        layout.Controls.Add(_messageLabel, 0, 6);
        layout.SetColumnSpan(_messageLabel, 2);
        layout.Controls.Add(_noteLabel, 0, 7);
        layout.SetColumnSpan(_noteLabel, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        actions.Controls.AddRange([closeButton, _deleteButton, _saveButton]);
        Controls.Add(actions);
        return layout;
    }

    private Control BuildClientSelector()
    {
        var searchPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        searchPanel.Controls.AddRange([_clientSearchTextBox, _clientSearchButton]);

        var selectorPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, AutoSize = true };
        selectorPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        selectorPanel.Controls.Add(searchPanel, 0, 0);
        selectorPanel.Controls.Add(_clientComboBox, 0, 1);
        return selectorPanel;
    }

    private Control BuildProductSection()
    {
        var searchPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        searchPanel.Controls.AddRange([_productSearchTextBox, _productSearchButton]);

        var quantityPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        quantityPanel.Controls.AddRange([new Label { Text = "Cantidad", AutoSize = true, Anchor = AnchorStyles.Left }, _productQuantityNumericUpDown]);

        var actionsPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        actionsPanel.Controls.AddRange([_addLineButton, _removeLineButton]);

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty, AutoSize = true };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(searchPanel, 0, 0);
        panel.Controls.Add(_productComboBox, 0, 1);
        panel.Controls.Add(quantityPanel, 0, 2);
        panel.Controls.Add(actionsPanel, 0, 3);
        return panel;
    }

    private void ConfigureLineColumns()
    {
        _lineGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(SaleLineRow.ProductDescription), HeaderText = "Producto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
        _lineGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(SaleLineRow.Quantity), HeaderText = "Cantidad", Width = 80, ReadOnly = true });
        _lineGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(SaleLineRow.UnitPrice), HeaderText = "Precio", Width = 90, ReadOnly = true, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _lineGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(SaleLineRow.LineTotal), HeaderText = "Subtotal", Width = 90, ReadOnly = true, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _lineGrid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(SaleLineRow.ProductIsActive), HeaderText = "Activo", Width = 65, ReadOnly = true });
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private async Task LoadSaleAsync()
    {
        _isLoading = true;
        try
        {
            await SearchClientsAsync();
            await SearchProductsAsync();

            if (!_saleId.HasValue)
            {
                _soldAtPicker.Value = ClampToPickerRange(DateTime.Now, _soldAtPicker);
                _statusValueLabel.Text = "Nueva";
                UpdateTotalLabel();
                ApplyModeState();
                return;
            }

            var sale = await _saleService.GetAsync(_saleId.Value);
            if (sale is null)
            {
                _messageLabel.Text = "No se encontró la venta.";
                _statusValueLabel.Text = "No disponible";
                UpdateTotalLabel();
                ApplyModeState();
                return;
            }

            _clientSearchTextBox.Text = sale.ClientName;
            await SearchClientsAsync(sale.ClientId, sale.ClientName);
            SelectClient(sale.ClientId);
            _soldAtPicker.Value = ClampToPickerRange(sale.SoldAt, _soldAtPicker);
            LoadLineRows(sale.Lines);
            _statusValueLabel.Text = sale.IsActive ? "Activa" : "Anulada";
            _deleteButton.Enabled = _canMutate && sale.IsActive;

            var firstLine = sale.Lines.FirstOrDefault();
            if (firstLine is not null)
            {
                _productSearchTextBox.Text = firstLine.ProductDescription;
                await SearchProductsAsync(firstLine.ProductId, firstLine.ProductDescription);
                SelectProduct(firstLine.ProductId);
            }

            UpdateTotalLabel();
            ApplyModeState();
        }
        finally
        {
            _isLoading = false;
            UpdateActionsState();
        }
    }

    private async Task SearchClientsAsync(int? preferredClientId = null, string? preferredClientName = null)
    {
        var currentClientId = preferredClientId ?? (_clientComboBox.SelectedItem as ClientOption)?.Id;
        var clients = (await _clientService.SearchAsync(string.IsNullOrWhiteSpace(_clientSearchTextBox.Text) ? null : _clientSearchTextBox.Text.Trim()))
            .OrderBy(client => client.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(client => new ClientOption(client.Id, client.FullName))
            .ToList();

        if (currentClientId.HasValue && clients.All(client => client.Id != currentClientId.Value))
        {
            var preferredClient = await _clientService.GetAsync(currentClientId.Value);
            if (preferredClient is not null)
            {
                clients.Add(new ClientOption(preferredClient.Id, preferredClient.FullName));
            }
            else if (!string.IsNullOrWhiteSpace(preferredClientName))
            {
                clients.Add(new ClientOption(currentClientId.Value, preferredClientName));
            }
        }

        _clientComboBox.Items.Clear();
        foreach (var client in clients.DistinctBy(client => client.Id))
        {
            _clientComboBox.Items.Add(client);
        }

        if (currentClientId.HasValue)
        {
            SelectClient(currentClientId.Value);
        }
        else if (_clientComboBox.Items.Count > 0)
        {
            _clientComboBox.SelectedIndex = 0;
        }
    }

    private async Task SearchProductsAsync(int? preferredProductId = null, string? preferredProductName = null)
    {
        var currentProductId = preferredProductId ?? (_productComboBox.SelectedItem as ProductOption)?.Id;
        var products = (await _productService.SearchAsync(string.IsNullOrWhiteSpace(_productSearchTextBox.Text) ? null : _productSearchTextBox.Text.Trim()))
            .Where(product => product.IsActive)
            .OrderBy(product => product.Description, StringComparer.OrdinalIgnoreCase)
            .Select(product => new ProductOption(product.Id, product.Description, product.SalePrice, product.CurrentStock, product.IsActive, $"{product.Description} (stock: {product.CurrentStock}, precio: {product.SalePrice:N2})"))
            .ToList();

        if (currentProductId.HasValue && products.All(product => product.Id != currentProductId.Value))
        {
            var preferredProduct = await _productService.GetAsync(currentProductId.Value);
            if (preferredProduct is not null)
            {
                var suffix = preferredProduct.IsActive ? string.Empty : " - inactivo";
                products.Add(new ProductOption(preferredProduct.Id, preferredProduct.Description, preferredProduct.SalePrice, preferredProduct.CurrentStock, preferredProduct.IsActive, $"{preferredProduct.Description}{suffix} (stock: {preferredProduct.CurrentStock}, precio: {preferredProduct.SalePrice:N2})"));
            }
            else if (!string.IsNullOrWhiteSpace(preferredProductName))
            {
                products.Add(new ProductOption(currentProductId.Value, preferredProductName, 0m, 0, false, preferredProductName));
            }
        }

        _productComboBox.Items.Clear();
        foreach (var product in products.DistinctBy(product => product.Id))
        {
            _productComboBox.Items.Add(product);
        }

        if (currentProductId.HasValue)
        {
            SelectProduct(currentProductId.Value);
        }
        else if (_productComboBox.Items.Count > 0)
        {
            _productComboBox.SelectedIndex = 0;
        }
    }

    private void LoadLineRows(IReadOnlyList<SaleLineDetails> lines)
    {
        _lineRows.Clear();
        _lineRows.AddRange(lines.Select(line => new SaleLineRow(line.ProductId, line.ProductDescription, line.Quantity, line.UnitPrice, line.ProductIsActive)));
        _lineBindingSource.ResetBindings(false);
        UpdateTotalLabel();
    }

    private void SelectClient(int clientId)
    {
        var client = _clientComboBox.Items.OfType<ClientOption>().FirstOrDefault(option => option.Id == clientId);
        if (client is not null)
        {
            _clientComboBox.SelectedItem = client;
        }
    }

    private void SelectProduct(int productId)
    {
        var product = _productComboBox.Items.OfType<ProductOption>().FirstOrDefault(option => option.Id == productId);
        if (product is not null)
        {
            _productComboBox.SelectedItem = product;
        }
    }

    private void ApplyModeState()
    {
        var readOnly = !_canCreate;
        _clientSearchTextBox.ReadOnly = readOnly;
        _clientSearchButton.Enabled = !readOnly;
        _clientComboBox.Enabled = !readOnly;
        _soldAtPicker.Enabled = !readOnly;
        _productSearchTextBox.ReadOnly = readOnly;
        _productSearchButton.Enabled = !readOnly;
        _productComboBox.Enabled = !readOnly;
        _productQuantityNumericUpDown.Enabled = !readOnly;
        _addLineButton.Enabled = !readOnly;
        _removeLineButton.Enabled = !readOnly && _lineGrid.CurrentRow?.DataBoundItem is SaleLineRow;
        _lineGrid.ReadOnly = true;
    }

    private void AddSelectedLine()
    {
        if (!_canCreate || _productComboBox.SelectedItem is not ProductOption selected)
        {
            return;
        }

        _messageLabel.Text = string.Empty;
        var quantity = (int)_productQuantityNumericUpDown.Value;
        var existing = _lineRows.FirstOrDefault(row => row.ProductId == selected.Id);
        if (existing is null)
        {
            _lineRows.Add(new SaleLineRow(selected.Id, selected.Description, quantity, selected.UnitPrice, selected.IsActive));
        }
        else
        {
            existing.Quantity += quantity;
            existing.UnitPrice = selected.UnitPrice;
            existing.ProductIsActive = selected.IsActive;
            existing.RefreshTotal();
        }

        _lineBindingSource.ResetBindings(false);
        UpdateTotalLabel();
        UpdateActionsState();
    }

    private void RemoveSelectedLine()
    {
        if (!_canCreate || _lineGrid.CurrentRow?.DataBoundItem is not SaleLineRow selected)
        {
            return;
        }

        _messageLabel.Text = string.Empty;
        _lineRows.Remove(selected);
        _lineBindingSource.ResetBindings(false);
        UpdateTotalLabel();
        UpdateActionsState();
    }

    private IReadOnlyList<SaveSaleLineRequest> BuildLines() =>
        _lineRows
            .Where(line => line.ProductId > 0)
            .Select(line => new SaveSaleLineRequest(line.ProductId, line.Quantity))
            .ToList();

    private async Task SaveAsync()
    {
        if (!_canCreate)
        {
            return;
        }

        _messageLabel.Text = string.Empty;
        if (MessageBox.Show(this, "¿Confirmar la venta?", "Ventas", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        var clientId = (_clientComboBox.SelectedItem as ClientOption)?.Id ?? 0;
        var result = await _saleService.SaveAsync(new SaveSaleRequest(clientId, _soldAtPicker.Value, BuildLines()));
        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private async Task DeleteAsync()
    {
        if (!_saleId.HasValue || !_deleteButton.Enabled)
        {
            return;
        }

        _messageLabel.Text = string.Empty;
        if (MessageBox.Show(this, "¿Anular la venta y restaurar el stock?", "Ventas", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        var result = await _saleService.DeleteAsync(_saleId.Value);
        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void UpdateTotalLabel() => _totalValueLabel.Text = _lineRows.Sum(line => line.LineTotal).ToString("N2");

    private void UpdateActionsState()
    {
        if (_isLoading)
        {
            return;
        }

        _removeLineButton.Enabled = _canCreate && _lineGrid.CurrentRow?.DataBoundItem is SaleLineRow;
    }

    private static async Task SearchOnEnterAsync(KeyEventArgs eventArgs, Func<Task> action)
    {
        if (eventArgs.KeyCode != Keys.Enter)
        {
            return;
        }

        eventArgs.SuppressKeyPress = true;
        await action();
    }

    private static DateTime ClampToPickerRange(DateTime value, DateTimePicker picker)
    {
        if (value < picker.MinDate)
        {
            return picker.MinDate;
        }

        if (value > picker.MaxDate)
        {
            return picker.MaxDate;
        }

        return value;
    }

    private sealed record ClientOption(int Id, string DisplayText);

    private sealed record ProductOption(int Id, string Description, decimal UnitPrice, int CurrentStock, bool IsActive, string DisplayText);

    private sealed class SaleLineRow(int productId, string productDescription, int quantity, decimal unitPrice, bool productIsActive)
    {
        public int ProductId { get; } = productId;
        public string ProductDescription { get; } = productDescription;
        public int Quantity { get; set; } = quantity;
        public decimal UnitPrice { get; set; } = unitPrice;
        public decimal LineTotal { get; private set; } = Math.Round(unitPrice * quantity, 2, MidpointRounding.AwayFromZero);
        public bool ProductIsActive { get; set; } = productIsActive;

        public void RefreshTotal() => LineTotal = Math.Round(UnitPrice * Quantity, 2, MidpointRounding.AwayFromZero);
    }
}
