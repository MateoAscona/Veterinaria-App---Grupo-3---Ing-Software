using VeterinaryApp.Application.Consultations;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Application.Products;

namespace VeterinaryApp.WinForms.Consultations;

public sealed class PetClinicalHistoryForm : Form
{
    private readonly ConsultationService _consultationService;
    private readonly PetService _petService;
    private readonly ProductService _productService;
    private readonly PetSummary _pet;
    private readonly bool _canSave;
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false
    };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Label _emptyStateLabel = new() { AutoSize = true, Text = "La mascota seleccionada no tiene consultas registradas.", Visible = false };
    private readonly Button _openButton;

    public PetClinicalHistoryForm(ConsultationService consultationService, PetService petService, ProductService productService, PetSummary pet, bool canSave)
    {
        _consultationService = consultationService;
        _petService = petService;
        _productService = productService;
        _pet = pet;
        _canSave = canSave;
        _openButton = new Button { Text = _canSave ? "Abrir consulta" : "Ver consulta", Width = 120, Enabled = false };

        Text = $"Historia clínica - {pet.Name}";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(980, 560);
        MinimumSize = new Size(900, 480);

        ConsultationGridSupport.ConfigureColumns(_grid);
        _openButton.Click += async (_, _) => await OpenSelectedAsync();
        _grid.CellDoubleClick += async (_, _) => await OpenSelectedAsync();

        Controls.Add(BuildLayout());
        Load += async (_, _) => await LoadHistoryAsync();
    }

    private Control BuildLayout()
    {
        var closeButton = new Button { Text = "Cerrar", Width = 90 };
        closeButton.Click += (_, _) => Close();

        var statusPanel = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty
        };
        statusPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusPanel.Controls.Add(_messageLabel, 0, 0);
        statusPanel.Controls.Add(_emptyStateLabel, 0, 1);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        actions.Controls.AddRange([closeButton, _openButton]);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            ColumnCount = 1,
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(BuildPetHeader(), 0, 0);
        layout.Controls.Add(statusPanel, 0, 1);
        layout.Controls.Add(_grid, 0, 2);
        layout.Controls.Add(actions, 0, 3);
        return layout;
    }

    private Control BuildPetHeader()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 4,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 12)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddHeaderRow(layout, 0, "Mascota", _pet.Name);
        AddHeaderRow(layout, 1, "Cliente", _pet.ClientName);
        AddHeaderRow(layout, 2, "Especie", _pet.Species);
        AddHeaderRow(layout, 3, "Raza", string.IsNullOrWhiteSpace(_pet.Breed) ? "Sin raza especificada" : _pet.Breed);
        return layout;
    }

    private static void AddHeaderRow(TableLayoutPanel layout, int row, string label, string value)
    {
        layout.Controls.Add(new Label { Text = $"{label}:", AutoSize = true, Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold), Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(new Label { Text = value, AutoSize = true, Anchor = AnchorStyles.Left }, 1, row);
    }

    private async Task LoadHistoryAsync()
    {
        _messageLabel.Text = string.Empty;
        var rows = ConsultationGridSupport.CreateRows(await _consultationService.ListByPetAsync(_pet.Id));
        _grid.DataSource = rows;
        _emptyStateLabel.Visible = rows.Count == 0;
        _openButton.Enabled = rows.Count > 0;

        if (_grid.Rows.Count > 0)
        {
            _grid.ClearSelection();
            _grid.CurrentCell = _grid.Rows[0].Cells[0];
            _grid.Rows[0].Selected = true;
        }
    }

    private async Task OpenSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not ConsultationGridRow selected)
        {
            return;
        }

        using var form = new ConsultationDetailForm(_consultationService, _petService, _productService, selected.Id, _canSave);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadHistoryAsync();
        }
    }
}
