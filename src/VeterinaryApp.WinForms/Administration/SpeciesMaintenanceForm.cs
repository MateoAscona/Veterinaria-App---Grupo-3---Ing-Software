using VeterinaryApp.Application.Pets;

namespace VeterinaryApp.WinForms.Administration;

public sealed class SpeciesMaintenanceForm : Form
{
    private readonly PetService _petService;
    private readonly bool _canSave;
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };
    private readonly TextBox _descriptionTextBox = new() { Width = 220 };
    private readonly CheckBox _activeCheckBox = new() { Text = "Activo", Checked = true, AutoSize = true };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };

    public SpeciesMaintenanceForm(PetService petService, bool canSave)
    {
        _petService = petService;
        _canSave = canSave;
        Text = "Especies";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(560, 360);

        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(PetLookupOption.Description), HeaderText = "Descripción", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(PetLookupOption.IsActive), HeaderText = "Activo", Width = 70 });

        var saveButton = new Button { Text = "Guardar", Width = 90, Enabled = canSave };
        var newButton = new Button { Text = "Nuevo", Width = 80, Enabled = canSave };
        var closeButton = new Button { Text = "Cerrar", Width = 90, DialogResult = DialogResult.Cancel };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 72, Padding = new Padding(8), WrapContents = true };
        top.Controls.AddRange([new Label { Text = "Descripción", AutoSize = true }, _descriptionTextBox, _activeCheckBox, newButton, saveButton, closeButton, _messageLabel]);

        Controls.Add(_grid);
        Controls.Add(top);
        _descriptionTextBox.ReadOnly = !canSave;
        _activeCheckBox.Enabled = canSave;
        newButton.Click += (_, _) => ClearSelection();
        saveButton.Click += async (_, _) => await SaveAsync();
        _grid.SelectionChanged += (_, _) => LoadSelected();
        Load += async (_, _) => await LoadAsync();
    }

    private void ClearSelection()
    {
        _grid.ClearSelection();
        _descriptionTextBox.Clear();
        _activeCheckBox.Checked = true;
        _messageLabel.Text = string.Empty;
    }

    private async Task LoadAsync(int? selectedId = null)
    {
        _grid.DataSource = (await _petService.ListSpeciesAsync(false)).ToList();

        if (!selectedId.HasValue)
        {
            return;
        }

        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.DataBoundItem is PetLookupOption option && option.Id == selectedId.Value)
            {
                row.Selected = true;
                _grid.CurrentCell = row.Cells[0];
                break;
            }
        }
    }

    private void LoadSelected()
    {
        if (_grid.CurrentRow?.DataBoundItem is not PetLookupOption selected)
        {
            return;
        }

        _descriptionTextBox.Text = selected.Description;
        _activeCheckBox.Checked = selected.IsActive;
    }

    private async Task SaveAsync()
    {
        if (!_canSave)
        {
            return;
        }

        _messageLabel.Text = string.Empty;
        var id = _grid.SelectedRows.Count > 0 ? (_grid.CurrentRow?.DataBoundItem as PetLookupOption)?.Id : null;
        var result = await _petService.SaveSpeciesAsync(new SaveSpeciesRequest(id, _descriptionTextBox.Text, _activeCheckBox.Checked));
        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        await LoadAsync(result.Value);
    }
}
