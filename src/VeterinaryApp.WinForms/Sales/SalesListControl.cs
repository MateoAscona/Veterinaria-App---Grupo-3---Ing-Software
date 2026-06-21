using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Sales;
using VeterinaryApp.Application.Security;

namespace VeterinaryApp.WinForms.Sales;

public sealed class SalesListControl : UserControl
{
    private readonly SaleService _saleService;
    private readonly ClientService _clientService;
    private readonly ProductService _productService;
    private readonly bool _canMutate;
    private readonly TextBox _searchTextBox = new() { Width = 260 };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };

    public SalesListControl(SaleService saleService, ClientService clientService, ProductService productService, ICurrentSession session, IPermissionService permissions)
    {
        _saleService = saleService;
        _clientService = clientService;
        _productService = productService;
        _canMutate = session.User is not null && permissions.CanMutateSales(session.User.Role);
        Dock = DockStyle.Fill;

        ConfigureColumns();

        var searchButton = new Button { Text = "Buscar", Width = 90 };
        var newButton = new Button { Text = "Nueva venta", Width = 110, Enabled = _canMutate };
        var viewButton = new Button { Text = "Ver", Width = 90 };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(0, 0, 0, 8) };
        top.Controls.AddRange([
            new Label { Text = "Cliente o fecha", AutoSize = true, Anchor = AnchorStyles.Left },
            _searchTextBox,
            searchButton,
            newButton,
            viewButton]);

        Controls.Add(_grid);
        Controls.Add(top);

        searchButton.Click += async (_, _) => await LoadAsync();
        newButton.Click += async (_, _) => await OpenDetailAsync(null);
        viewButton.Click += async (_, _) => await OpenSelectedAsync();
        _grid.CellDoubleClick += async (_, _) => await OpenSelectedAsync();
        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var rows = (await _saleService.SearchAsync(_searchTextBox.Text))
            .Select(sale => new SaleGridRow(
                sale.Id,
                sale.SoldAt,
                sale.ClientName,
                sale.TotalAmount,
                sale.IsActive ? "Activa" : "Anulada"))
            .ToList();

        _grid.DataSource = rows;
    }

    private async Task OpenSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not SaleGridRow selected)
        {
            return;
        }

        await OpenDetailAsync(selected.Id);
    }

    private async Task OpenDetailAsync(int? saleId)
    {
        using var form = new SaleDetailForm(_saleService, _clientService, _productService, saleId, _canMutate);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadAsync();
        }
    }

    private void ConfigureColumns()
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(SaleGridRow.SoldAt),
            HeaderText = "Fecha",
            Width = 135,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "g" }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(SaleGridRow.ClientName),
            HeaderText = "Cliente",
            Width = 220
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(SaleGridRow.TotalAmount),
            HeaderText = "Total",
            Width = 110,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(SaleGridRow.Status),
            HeaderText = "Estado",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });
    }

    private sealed record SaleGridRow(int Id, DateTime SoldAt, string ClientName, decimal TotalAmount, string Status);
}
