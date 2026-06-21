using VeterinaryApp.Application.Pets;

namespace VeterinaryApp.WinForms.Administration;

public sealed class BreedMaintenanceForm : Form
{
    private readonly PetService _petService;
    private readonly bool _canSave;
    private readonly ComboBox _speciesComboBox = new() { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };
    private readonly TextBox _descriptionTextBox = new() { Width = 220 };
    private readonly CheckBox _activeCheckBox = new() { Text = "Activo", Checked = true, AutoSize = true };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private bool _isLoading;

    public BreedMaintenanceForm(PetService petService, bool canSave)
    {
        _petService = petService;
        _canSave = canSave;
        Text = "Razas";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 400);

        _speciesComboBox.DisplayMember = nameof(PetLookupOption.Description);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(PetLookupOption.Description), HeaderText = "Descripción", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(PetLookupOption.IsActive), HeaderText = "Activo", Width = 70 });

        var saveButton = new Button { Text = "Guardar", Width = 90, Enabled = canSave };
        var newButton = new Button { Text = "Nuevo", Width = 80, Enabled = canSave };
        var closeButton = new Button { Text = "Cerrar", Width = 90, DialogResult = DialogResult.Cancel };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 104, Padding = new Padding(8), WrapContents = true };
        top.Controls.AddRange([
            new Label { Text = "Especie", AutoSize = true }, _speciesComboBox,
            new Label { Text = "Descripción", AutoSize = true }, _descriptionTextBox,
            _activeCheckBox,
            newButton,
            saveButton,
            closeButton,
            _messageLabel]);

        Controls.Add(_grid);
        Controls.Add(top);
        _speciesComboBox.Enabled = true;
        _descriptionTextBox.ReadOnly = !canSave;
        _activeCheckBox.Enabled = canSave;
        _speciesComboBox.SelectedIndexChanged += async (_, _) => await RefreshBreedsAsync();
        _grid.SelectionChanged += (_, _) => LoadSelected();
        newButton.Click += (_, _) => ClearSelection();
        saveButton.Click += async (_, _) => await SaveAsync();
        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _isLoading = true;
        try
        {
            _speciesComboBox.Items.Clear();
            foreach (var species in await _petService.ListSpeciesAsync(false))
            {
                _speciesComboBox.Items.Add(species);
            }

            if (_speciesComboBox.Items.Count > 0)
            {
                _speciesComboBox.SelectedIndex = 0;
            }
        }
        finally
        {
            _isLoading = false;
        }

        await RefreshBreedsAsync();
    }

    private async Task RefreshBreedsAsync(int? selectedBreedId = null)
    {
        if (_isLoading)
        {
            return;
        }

        var speciesId = (_speciesComboBox.SelectedItem as PetLookupOption)?.Id ?? 0;
        _grid.DataSource = speciesId > 0 ? (await _petService.ListBreedsAsync(speciesId, false)).ToList() : new List<PetLookupOption>();

        if (!selectedBreedId.HasValue)
        {
            return;
        }

        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.DataBoundItem is PetLookupOption option && option.Id == selectedBreedId.Value)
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

    private void ClearSelection()
    {
        _grid.ClearSelection();
        _descriptionTextBox.Clear();
        _activeCheckBox.Checked = true;
        _messageLabel.Text = string.Empty;
    }

    private async Task SaveAsync()
    {
        if (!_canSave)
        {
            return;
        }

        _messageLabel.Text = string.Empty;
        var speciesId = (_speciesComboBox.SelectedItem as PetLookupOption)?.Id ?? 0;
        var id = _grid.SelectedRows.Count > 0 ? (_grid.CurrentRow?.DataBoundItem as PetLookupOption)?.Id : null;
        var result = await _petService.SaveBreedAsync(new SaveBreedRequest(id, speciesId, _descriptionTextBox.Text, _activeCheckBox.Checked));
        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        await RefreshBreedsAsync(result.Value);
    }
}
