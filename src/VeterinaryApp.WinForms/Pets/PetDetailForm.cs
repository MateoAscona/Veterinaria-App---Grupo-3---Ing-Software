using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Domain.Pets;

namespace VeterinaryApp.WinForms.Pets;

public sealed class PetDetailForm : Form
{
    private readonly PetService _petService;
    private readonly ClientService _clientService;
    private readonly int? _petId;
    private readonly bool _canSave;
    private readonly TextBox _nameTextBox = new() { Width = 260 };
    private readonly ComboBox _speciesComboBox = new() { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _breedComboBox = new() { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _birthDatePicker = new() { Width = 160, Format = DateTimePickerFormat.Short, ShowCheckBox = true };
    private readonly ComboBox _sexComboBox = new() { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _colorTextBox = new() { Width = 260 };
    private readonly TextBox _observationsTextBox = new() { Width = 260, Multiline = true, Height = 70 };
    private readonly ComboBox _clientComboBox = new() { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox _activeCheckBox = new() { Text = "Activo", Checked = true, AutoSize = true };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private bool _isLoadingSelections;

    public PetDetailForm(PetService petService, ClientService clientService, int? petId, bool canSave)
    {
        _petService = petService;
        _clientService = clientService;
        _petId = petId;
        _canSave = canSave;
        Text = petId.HasValue ? "Detalle de la mascota" : "Nueva mascota";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(450, 510);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        _sexComboBox.DataSource = new[]
        {
            new OpcionSexo(PetSex.Unknown, "No especificado"),
            new OpcionSexo(PetSex.Female, "Hembra"),
            new OpcionSexo(PetSex.Male, "Macho")
        };
        _sexComboBox.DisplayMember = nameof(OpcionSexo.Texto);
        _sexComboBox.ValueMember = nameof(OpcionSexo.Valor);
        _speciesComboBox.DisplayMember = nameof(LookupOption.DisplayText);
        _breedComboBox.DisplayMember = nameof(LookupOption.DisplayText);
        _speciesComboBox.SelectedIndexChanged += async (_, _) =>
        {
            if (_isLoadingSelections)
            {
                return;
            }

            await LoadBreedOptionsAsync();
        };

        Controls.Add(BuildLayout());
        Load += async (_, _) => await LoadPetAsync();
    }

    private Control BuildLayout()
    {
        var saveButton = new Button { Text = "Guardar", Enabled = _canSave, Width = 90 };
        var cancelButton = new Button { Text = "Cerrar", Width = 90 };
        saveButton.Click += async (_, _) => await SaveAsync();
        cancelButton.Click += (_, _) => Close();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 12 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Nombre", _nameTextBox);
        AddRow(layout, 1, "Especie", _speciesComboBox);
        AddRow(layout, 2, "Raza", _breedComboBox);
        AddRow(layout, 3, "Fecha de nacimiento", _birthDatePicker);
        AddRow(layout, 4, "Sexo", _sexComboBox);
        AddRow(layout, 5, "Color", _colorTextBox);
        AddRow(layout, 6, "Cliente responsable", _clientComboBox);
        AddRow(layout, 7, "Observaciones", _observationsTextBox);
        layout.Controls.Add(_activeCheckBox, 1, 8);
        layout.Controls.Add(_messageLabel, 0, 9);
        layout.SetColumnSpan(_messageLabel, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.AddRange([cancelButton, saveButton]);
        layout.Controls.Add(actions, 1, 10);
        return layout;
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private async Task LoadPetAsync()
    {
        var clients = await _clientService.SearchAsync(null);
        _clientComboBox.DataSource = clients.ToList();
        _clientComboBox.DisplayMember = nameof(ClientSummary.FullName);
        _clientComboBox.ValueMember = nameof(ClientSummary.Id);

        PetDetails? pet = null;
        if (_petId.HasValue)
        {
            pet = await _petService.GetAsync(_petId.Value);
        }

        _isLoadingSelections = true;
        try
        {
            await LoadSpeciesOptionsAsync(pet?.SpeciesId);
            await LoadBreedOptionsAsync(pet?.BreedId);
        }
        finally
        {
            _isLoadingSelections = false;
        }

        if (!_petId.HasValue)
        {
            return;
        }

        if (pet is null)
        {
            _messageLabel.Text = "No se encontró la mascota.";
            return;
        }

        _nameTextBox.Text = pet.Name;
        _birthDatePicker.Checked = pet.BirthDate.HasValue;
        if (pet.BirthDate.HasValue)
        {
            _birthDatePicker.Value = pet.BirthDate.Value.ToDateTime(TimeOnly.MinValue);
        }
        _sexComboBox.SelectedValue = pet.Sex;
        _colorTextBox.Text = pet.Color;
        _observationsTextBox.Text = pet.Observations;
        _activeCheckBox.Checked = pet.IsActive;
        _clientComboBox.SelectedValue = pet.ClientId;
    }

    private async Task LoadSpeciesOptionsAsync(int? selectedSpeciesId = null)
    {
        var speciesOptions = (await _petService.ListSpeciesAsync())
            .OrderBy(option => option.Description, StringComparer.OrdinalIgnoreCase)
            .Select(option => new LookupOption(option.Id, option.Description))
            .ToList();

        _speciesComboBox.Items.Clear();
        _speciesComboBox.Items.Add(new LookupOption(null, "Seleccionar especie"));
        foreach (var species in speciesOptions)
        {
            _speciesComboBox.Items.Add(species);
        }

        SelectLookupOption(_speciesComboBox, selectedSpeciesId);
    }

    private async Task LoadBreedOptionsAsync(int? selectedBreedId = null)
    {
        var selectedSpeciesId = GetSelectedLookupId(_speciesComboBox);
        var breedOptions = selectedSpeciesId.HasValue
            ? (await _petService.ListBreedsAsync(selectedSpeciesId.Value))
                .OrderBy(option => option.Description, StringComparer.OrdinalIgnoreCase)
                .Select(option => new LookupOption(option.Id, option.Description))
                .ToList()
            : [];

        _breedComboBox.Items.Clear();
        _breedComboBox.Items.Add(new LookupOption(null, "Sin raza especificada"));
        foreach (var breed in breedOptions)
        {
            _breedComboBox.Items.Add(breed);
        }

        _breedComboBox.Enabled = selectedSpeciesId.HasValue;
        SelectLookupOption(_breedComboBox, selectedBreedId);
    }

    private async Task SaveAsync()
    {
        _messageLabel.Text = string.Empty;
        var clientId = _clientComboBox.SelectedValue is int value ? value : 0;
        var birthDate = _birthDatePicker.Checked ? DateOnly.FromDateTime(_birthDatePicker.Value) : (DateOnly?)null;
        var sex = _sexComboBox.SelectedValue is PetSex selectedSex ? selectedSex : PetSex.Unknown;
        var speciesId = GetSelectedLookupId(_speciesComboBox) ?? 0;
        var breedId = GetSelectedLookupId(_breedComboBox);
        var result = await _petService.SaveAsync(new SavePetRequest(_petId, _nameTextBox.Text, speciesId, breedId, birthDate, sex, _colorTextBox.Text, _observationsTextBox.Text, _activeCheckBox.Checked, clientId));
        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private static int? GetSelectedLookupId(ComboBox comboBox)
    {
        var selectedId = (comboBox.SelectedItem as LookupOption)?.Id;
        return selectedId is > 0 ? selectedId : null;
    }

    private static void SelectLookupOption(ComboBox comboBox, int? id)
    {
        var selected = comboBox.Items.OfType<LookupOption>().FirstOrDefault(option => option.Id == id)
            ?? comboBox.Items.OfType<LookupOption>().FirstOrDefault(option => option.Id is null);
        if (selected is not null)
        {
            comboBox.SelectedItem = selected;
        }
    }

    private sealed record OpcionSexo(PetSex Valor, string Texto);
    private sealed record LookupOption(int? Id, string DisplayText);
}
