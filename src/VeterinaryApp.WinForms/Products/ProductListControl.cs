using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Security;

namespace VeterinaryApp.WinForms.Products;

public sealed class ProductListControl : UserControl
{
    private const string CurrentStockColumnName = "CurrentStock";
    private const string MinimumStockColumnName = "MinimumStock";
    private const string StockStatusColumnName = "StockStatus";

    private readonly ProductService _productService;
    private readonly bool _canSave;
    private readonly TextBox _searchTextBox = new() { Width = 260 };
    private readonly CheckBox _lowStockOnlyCheckBox = new() { Text = "Solo bajo stock", AutoSize = true };
    private readonly Label _lowStockAlertLabel = new()
    {
        Dock = DockStyle.Top,
        Height = 44,
        Visible = false,
        Padding = new Padding(12, 6, 12, 6),
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.MistyRose,
        ForeColor = Color.Firebrick,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };
    private readonly Font _lowStockFont;

    public ProductListControl(ProductService productService, ICurrentSession session, IPermissionService permissions)
    {
        _productService = productService;
        _canSave = session.User is not null && permissions.CanMutateProducts(session.User.Role);
        _lowStockFont = new Font(Font, FontStyle.Bold);
        Dock = DockStyle.Fill;

        ConfigureColumns();

        var searchButton = new Button { Text = "Buscar", Width = 90 };
        var newButton = new Button { Text = "Nuevo producto", Width = 120, Enabled = _canSave };
        var editButton = new Button { Text = _canSave ? "Editar" : "Ver", Width = 90 };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 72, Padding = new Padding(0, 0, 0, 8), AutoSize = false, WrapContents = true };
        top.Controls.AddRange([
            new Label { Text = "Producto, tipo o proveedor", AutoSize = true, Anchor = AnchorStyles.Left },
            _searchTextBox,
            _lowStockOnlyCheckBox,
            searchButton,
            newButton,
            editButton]);

        Controls.Add(_grid);
        Controls.Add(_lowStockAlertLabel);
        Controls.Add(top);

        searchButton.Click += async (_, _) => await LoadAsync();
        _lowStockOnlyCheckBox.CheckedChanged += async (_, _) => await LoadAsync();
        newButton.Click += async (_, _) => await OpenDetailAsync(null);
        editButton.Click += async (_, _) => await OpenSelectedAsync();
        _grid.CellDoubleClick += async (_, _) => await OpenSelectedAsync();
        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var products = (await _productService.SearchAsync(_searchTextBox.Text, _lowStockOnlyCheckBox.Checked)).ToList();
        _grid.DataSource = products;
        UpdateLowStockAlert(products);
        ApplyLowStockRowStyles();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _lowStockFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private async Task OpenSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not ProductSummary selected)
        {
            return;
        }

        await OpenDetailAsync(selected.Id);
    }

    private async Task OpenDetailAsync(int? id)
    {
        using var form = new ProductDetailForm(_productService, id, _canSave);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadAsync();
        }
    }

    private void ConfigureColumns()
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProductSummary.Description), HeaderText = "Descripción", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProductSummary.ProductTypeDescription), HeaderText = "Tipo", Width = 150 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProductSummary.SupplierName), HeaderText = "Proveedor", Width = 170 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProductSummary.CostPrice), HeaderText = "Costo", Width = 85, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProductSummary.SalePrice), HeaderText = "Venta", Width = 85, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = CurrentStockColumnName, DataPropertyName = nameof(ProductSummary.CurrentStock), HeaderText = "Stock", Width = 75 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = MinimumStockColumnName, DataPropertyName = nameof(ProductSummary.MinimumStock), HeaderText = "Mínimo", Width = 75 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = StockStatusColumnName, HeaderText = "Estado stock", Width = 135, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(ProductSummary.IsActive), HeaderText = "Activo", Width = 65 });
    }

    private void UpdateLowStockAlert(IReadOnlyList<ProductSummary> products)
    {
        var lowStockCount = products.Count(product => product.IsLowStock);
        if (lowStockCount == 0)
        {
            _lowStockAlertLabel.Visible = false;
            _lowStockAlertLabel.Text = string.Empty;
            return;
        }

        var noun = lowStockCount == 1 ? "producto" : "productos";
        var verb = lowStockCount == 1 ? "requiere" : "requieren";
        _lowStockAlertLabel.Text = $"⚠ {lowStockCount} {noun} {verb} atención por bajo stock en los resultados actuales. Activá \"Solo bajo stock\" para enfocarte en ellos.";
        _lowStockAlertLabel.Visible = true;
    }

    private void ApplyLowStockRowStyles()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.DataBoundItem is not ProductSummary product)
            {
                continue;
            }

            ResetLowStockStyles(row);
            row.Cells[StockStatusColumnName].Value = product.IsLowStock ? "⚠ Bajo stock" : "✓ Stock suficiente";

            if (!product.IsLowStock)
            {
                continue;
            }

            row.DefaultCellStyle.BackColor = Color.MistyRose;
            row.DefaultCellStyle.SelectionBackColor = Color.IndianRed;
            row.DefaultCellStyle.SelectionForeColor = Color.White;

            HighlightWarningCell(row.Cells[CurrentStockColumnName]);
            HighlightWarningCell(row.Cells[MinimumStockColumnName]);
            HighlightWarningCell(row.Cells[StockStatusColumnName]);
        }
    }

    private void ResetLowStockStyles(DataGridViewRow row)
    {
        row.DefaultCellStyle.BackColor = Color.Empty;
        row.DefaultCellStyle.ForeColor = Color.Empty;
        row.DefaultCellStyle.SelectionBackColor = Color.Empty;
        row.DefaultCellStyle.SelectionForeColor = Color.Empty;

        ResetCellStyle(row.Cells[CurrentStockColumnName]);
        ResetCellStyle(row.Cells[MinimumStockColumnName]);
        ResetCellStyle(row.Cells[StockStatusColumnName]);
    }

    private void HighlightWarningCell(DataGridViewCell cell)
    {
        cell.Style.ForeColor = Color.Firebrick;
        cell.Style.SelectionForeColor = Color.White;
        cell.Style.Font = _lowStockFont;
    }

    private static void ResetCellStyle(DataGridViewCell cell)
    {
        cell.Style.ForeColor = Color.Empty;
        cell.Style.SelectionForeColor = Color.Empty;
        cell.Style.Font = null;
    }
}
