using VeterinaryApp.Application.Consultations;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Application.Products;

namespace VeterinaryApp.WinForms.Consultations;

public sealed class ConsultationDetailForm : Form
{
    private readonly ConsultationService _consultationService;
    private readonly PetService _petService;
    private readonly ProductService _productService;
    private readonly int? _consultationId;
    private readonly bool _canSave;
    private readonly TextBox _petSearchTextBox = new() { Width = 220 };
    private readonly Button _petSearchButton = new() { Text = "Buscar", Width = 90 };
    private readonly ComboBox _petComboBox = new() { Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _appointmentComboBox = new() { Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _veterinarianComboBox = new() { Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _performedAtPicker = new() { Width = 180, Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy HH:mm", ShowUpDown = true };
    private readonly NumericUpDown _feeNumericUpDown = new() { Width = 180, DecimalPlaces = 2, Maximum = 1000000, Increment = 100, ThousandsSeparator = true };
    private readonly TextBox _symptomsTextBox = new() { Width = 360, Multiline = true, Height = 70 };
    private readonly TextBox _diagnosisTextBox = new() { Width = 360, Multiline = true, Height = 70 };
    private readonly TextBox _treatmentTextBox = new() { Width = 360, Multiline = true, Height = 70 };
    private readonly TextBox _observationsTextBox = new() { Width = 360, Multiline = true, Height = 70 };
    private readonly TextBox _productSearchTextBox = new() { Width = 220 };
    private readonly Button _productSearchButton = new() { Text = "Buscar", Width = 90 };
    private readonly ComboBox _productComboBox = new() { Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _productQuantityNumericUpDown = new() { Width = 80, Minimum = 1, Maximum = 100000, Value = 1 };
    private readonly Button _addProductUsageButton = new() { Text = "Agregar", Width = 90 };
    private readonly Button _removeProductUsageButton = new() { Text = "Quitar", Width = 90 };
    private readonly DataGridView _productUsageGrid = new() { Height = 130, Dock = DockStyle.Top, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false };
    private readonly BindingSource _productUsageBindingSource = new();
    private readonly List<ProductUsageRow> _productUsageRows = [];
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private bool _isLoading;

    public ConsultationDetailForm(ConsultationService consultationService, PetService petService, ProductService productService, int? consultationId, bool canSave)
    {
        _consultationService = consultationService;
        _petService = petService;
        _productService = productService;
        _consultationId = consultationId;
        _canSave = canSave;
        Text = consultationId.HasValue ? (_canSave ? "Detalle de la consulta" : "Ver consulta") : "Nueva consulta";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 820);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        _petComboBox.DisplayMember = nameof(PetOption.DisplayText);
        _appointmentComboBox.DisplayMember = nameof(AppointmentOption.DisplayText);
        _veterinarianComboBox.DisplayMember = nameof(VeterinarianOption.DisplayText);
        _productComboBox.DisplayMember = nameof(ProductOption.DisplayText);
        _productUsageBindingSource.DataSource = _productUsageRows;
        _productUsageGrid.DataSource = _productUsageBindingSource;
        ConfigureProductUsageColumns();

        _petSearchButton.Click += async (_, _) => await SearchPetsAsync();
        _petSearchTextBox.KeyDown += async (_, eventArgs) =>
        {
            if (eventArgs.KeyCode == Keys.Enter)
            {
                eventArgs.SuppressKeyPress = true;
                await SearchPetsAsync();
            }
        };

        _productSearchButton.Click += async (_, _) => await SearchProductsAsync();
        _productSearchTextBox.KeyDown += async (_, eventArgs) =>
        {
            if (eventArgs.KeyCode == Keys.Enter)
            {
                eventArgs.SuppressKeyPress = true;
                await SearchProductsAsync();
            }
        };
        _addProductUsageButton.Click += (_, _) => AddProductUsage();
        _removeProductUsageButton.Click += (_, _) => RemoveSelectedProductUsage();
        _petComboBox.SelectedIndexChanged += async (_, _) =>
        {
            if (!_isLoading)
            {
                await RefreshAppointmentOptionsAsync();
            }
        };

        Controls.Add(BuildLayout());
        Load += async (_, _) => await LoadConsultationAsync();
    }

    private Control BuildLayout()
    {
        var saveButton = new Button { Text = "Guardar", Enabled = _canSave, Width = 90 };
        var cancelButton = new Button { Text = "Cerrar", Width = 90 };
        saveButton.Click += async (_, _) => await SaveAsync();
        cancelButton.Click += (_, _) => Close();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 12, AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Mascota", BuildPetSelector());
        AddRow(layout, 1, "Turno origen", _appointmentComboBox);
        AddRow(layout, 2, "Veterinario", _veterinarianComboBox);
        AddRow(layout, 3, "Fecha y hora", _performedAtPicker);
        AddRow(layout, 4, "Honorario", _feeNumericUpDown);
        AddRow(layout, 5, "Síntomas", _symptomsTextBox);
        AddRow(layout, 6, "Diagnóstico", _diagnosisTextBox);
        AddRow(layout, 7, "Tratamiento", _treatmentTextBox);
        AddRow(layout, 8, "Observaciones", _observationsTextBox);
        AddRow(layout, 9, "Productos usados", BuildProductUsageSection());
        layout.Controls.Add(_messageLabel, 0, 10);
        layout.SetColumnSpan(_messageLabel, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.AddRange([cancelButton, saveButton]);
        layout.Controls.Add(actions, 1, 11);
        return layout;
    }

    private Control BuildPetSelector()
    {
        var searchPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Margin = Padding.Empty
        };
        searchPanel.Controls.AddRange([_petSearchTextBox, _petSearchButton]);

        var selectorPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            AutoSize = true
        };
        selectorPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        selectorPanel.Controls.Add(searchPanel, 0, 0);
        selectorPanel.Controls.Add(_petComboBox, 0, 1);
        return selectorPanel;
    }

    private Control BuildProductUsageSection()
    {
        var searchPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        searchPanel.Controls.AddRange([_productSearchTextBox, _productSearchButton]);

        var quantityPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        quantityPanel.Controls.AddRange([new Label { Text = "Cantidad", AutoSize = true, Anchor = AnchorStyles.Left }, _productQuantityNumericUpDown]);

        var actionsPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        actionsPanel.Controls.AddRange([_addProductUsageButton, _removeProductUsageButton]);

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = Padding.Empty, AutoSize = true };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(searchPanel, 0, 0);
        panel.Controls.Add(_productComboBox, 0, 1);
        panel.Controls.Add(quantityPanel, 0, 2);
        panel.Controls.Add(actionsPanel, 0, 3);
        panel.Controls.Add(_productUsageGrid, 0, 4);
        return panel;
    }

    private void ConfigureProductUsageColumns()
    {
        _productUsageGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProductUsageRow.ProductDescription), HeaderText = "Producto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
        _productUsageGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProductUsageRow.Quantity), HeaderText = "Cantidad", Width = 90, ReadOnly = !_canSave });
        _productUsageGrid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(ProductUsageRow.ProductIsActive), HeaderText = "Activo", Width = 65, ReadOnly = true });
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private async Task LoadConsultationAsync()
    {
        _isLoading = true;
        try
        {
            await LoadReferenceDataAsync();

            if (!_consultationId.HasValue)
            {
                await SearchPetsAsync();
                ApplyReadOnlyState();
                return;
            }

            var consultation = await _consultationService.GetAsync(_consultationId.Value);
            if (consultation is null)
            {
                _messageLabel.Text = "No se encontró la consulta.";
                ApplyReadOnlyState();
                return;
            }

            _petSearchTextBox.Text = consultation.PetName;
            await LoadPetOptionsAsync(consultation.PetName, consultation.PetId);
            SelectPet(consultation.PetId);
            await RefreshAppointmentOptionsAsync(consultation.AppointmentId, consultation.AppointmentScheduledAt, consultation.AppointmentMotive);
            EnsureVeterinarianOption(consultation.VeterinarianUserId, consultation.VeterinarianName);
            SelectVeterinarian(consultation.VeterinarianUserId);
            _performedAtPicker.Value = ClampToPickerRange(consultation.PerformedAt, _performedAtPicker);
            _feeNumericUpDown.Value = decimal.Clamp(consultation.Fee, _feeNumericUpDown.Minimum, _feeNumericUpDown.Maximum);
            _symptomsTextBox.Text = consultation.Symptoms;
            _diagnosisTextBox.Text = consultation.Diagnosis;
            _treatmentTextBox.Text = consultation.Treatment;
            _observationsTextBox.Text = consultation.Observations;
            LoadProductUsageRows(consultation.ProductUsages);
            ApplyReadOnlyState();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async Task LoadReferenceDataAsync()
    {
        _petComboBox.Items.Clear();
        _appointmentComboBox.Items.Clear();

        _veterinarianComboBox.Items.Clear();
        foreach (var veterinarian in await _consultationService.GetVeterinarianOptionsAsync())
        {
            _veterinarianComboBox.Items.Add(new VeterinarianOption(veterinarian.Id, veterinarian.DisplayName));
        }

        if (_veterinarianComboBox.Items.Count > 0)
        {
            _veterinarianComboBox.SelectedIndex = 0;
        }

        _appointmentComboBox.Items.Add(AppointmentOption.None());
        _appointmentComboBox.SelectedIndex = 0;
        _performedAtPicker.Value = ClampToPickerRange(DateTime.Now, _performedAtPicker);
        _feeNumericUpDown.Value = 0;
        await SearchProductsAsync();
    }

    private async Task SearchProductsAsync()
    {
        var currentProductId = (_productComboBox.SelectedItem as ProductOption)?.Id;
        var products = (await _productService.SearchAsync(string.IsNullOrWhiteSpace(_productSearchTextBox.Text) ? null : _productSearchTextBox.Text.Trim()))
            .Where(product => product.IsActive)
            .OrderBy(product => product.Description, StringComparer.OrdinalIgnoreCase)
            .Select(product => new ProductOption(product.Id, product.Description, $"{product.Description} (stock: {product.CurrentStock})"))
            .ToList();

        _productComboBox.Items.Clear();
        foreach (var product in products)
        {
            _productComboBox.Items.Add(product);
        }

        if (currentProductId.HasValue)
        {
            var current = _productComboBox.Items.OfType<ProductOption>().FirstOrDefault(product => product.Id == currentProductId.Value);
            if (current is not null)
            {
                _productComboBox.SelectedItem = current;
                return;
            }
        }

        if (_productComboBox.Items.Count > 0)
        {
            _productComboBox.SelectedIndex = 0;
        }
    }

    private async Task SearchPetsAsync(int? preferredPetId = null)
    {
        await LoadPetOptionsAsync(_petSearchTextBox.Text, preferredPetId);
        await RefreshAppointmentOptionsAsync();
    }

    private async Task LoadPetOptionsAsync(string? term, int? preferredPetId = null)
    {
        var currentPetId = preferredPetId ?? (_petComboBox.SelectedItem as PetOption)?.Id;
        var pets = (await _petService.SearchAsync(string.IsNullOrWhiteSpace(term) ? null : term.Trim()))
            .OrderBy(pet => pet.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(pet => pet.ClientName, StringComparer.OrdinalIgnoreCase)
            .Select(pet => new PetOption(pet.Id, BuildPetDisplayText(pet.Name, pet.ClientName, pet.Species, pet.Breed)))
            .ToList();

        if (currentPetId.HasValue && pets.All(pet => pet.Id != currentPetId.Value))
        {
            var preferredPet = await _petService.GetAsync(currentPetId.Value);
            if (preferredPet is not null)
            {
                pets.Add(new PetOption(preferredPet.Id, BuildPetDisplayText(preferredPet.Name, preferredPet.ClientName, preferredPet.Species, preferredPet.Breed)));
            }
        }

        _petComboBox.Items.Clear();
        foreach (var pet in pets.DistinctBy(pet => pet.Id))
        {
            _petComboBox.Items.Add(pet);
        }

        if (_petComboBox.Items.Count == 0)
        {
            return;
        }

        if (currentPetId.HasValue)
        {
            SelectPet(currentPetId.Value);
            if (_petComboBox.SelectedIndex >= 0)
            {
                return;
            }
        }

        _petComboBox.SelectedIndex = 0;
    }

    private async Task RefreshAppointmentOptionsAsync(int? preferredAppointmentId = null, DateTime? preferredScheduledAt = null, string? preferredMotive = null)
    {
        var selectedPetId = (_petComboBox.SelectedItem as PetOption)?.Id;
        var currentAppointmentId = preferredAppointmentId ?? (_appointmentComboBox.SelectedItem as AppointmentOption)?.Id;
        _appointmentComboBox.Items.Clear();
        _appointmentComboBox.Items.Add(AppointmentOption.None());

        if (!selectedPetId.HasValue)
        {
            _appointmentComboBox.SelectedIndex = 0;
            return;
        }

        foreach (var candidate in await _consultationService.GetAppointmentCandidatesAsync(selectedPetId.Value))
        {
            _appointmentComboBox.Items.Add(new AppointmentOption(
                candidate.Id,
                $"#{candidate.Id} - {candidate.ScheduledAt:g} - {candidate.ClientName} - {candidate.Motive}"));
        }

        if (currentAppointmentId.HasValue && _appointmentComboBox.Items.OfType<AppointmentOption>().All(option => option.Id != currentAppointmentId.Value))
        {
            _appointmentComboBox.Items.Add(new AppointmentOption(
                currentAppointmentId.Value,
                BuildAppointmentLabel(currentAppointmentId.Value, preferredScheduledAt, preferredMotive)));
        }

        var selected = _appointmentComboBox.Items
            .OfType<AppointmentOption>()
            .FirstOrDefault(option => option.Id == currentAppointmentId);
        _appointmentComboBox.SelectedItem = selected ?? _appointmentComboBox.Items[0];
    }

    private void ApplyReadOnlyState()
    {
        _petSearchTextBox.ReadOnly = !_canSave;
        _petSearchButton.Enabled = _canSave;
        _petComboBox.Enabled = _canSave;
        _appointmentComboBox.Enabled = _canSave;
        _veterinarianComboBox.Enabled = _canSave;
        _performedAtPicker.Enabled = _canSave;
        _feeNumericUpDown.Enabled = _canSave;
        _symptomsTextBox.ReadOnly = !_canSave;
        _diagnosisTextBox.ReadOnly = !_canSave;
        _treatmentTextBox.ReadOnly = !_canSave;
        _observationsTextBox.ReadOnly = !_canSave;
        _productSearchTextBox.ReadOnly = !_canSave;
        _productSearchButton.Enabled = _canSave;
        _productComboBox.Enabled = _canSave;
        _productQuantityNumericUpDown.Enabled = _canSave;
        _addProductUsageButton.Enabled = _canSave;
        _removeProductUsageButton.Enabled = _canSave;
        _productUsageGrid.ReadOnly = !_canSave;
    }

    private async Task SaveAsync()
    {
        var petId = (_petComboBox.SelectedItem as PetOption)?.Id ?? 0;
        var appointmentId = (_appointmentComboBox.SelectedItem as AppointmentOption)?.Id;
        var veterinarianId = (_veterinarianComboBox.SelectedItem as VeterinarianOption)?.Id ?? 0;
        var result = await _consultationService.SaveAsync(new SaveConsultationRequest(
            _consultationId,
            petId,
            appointmentId,
            veterinarianId,
            _performedAtPicker.Value,
            _symptomsTextBox.Text,
            _diagnosisTextBox.Text,
            _treatmentTextBox.Text,
            _observationsTextBox.Text,
            _feeNumericUpDown.Value,
            BuildProductUsages()));

        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void SelectPet(int petId)
    {
        var pet = _petComboBox.Items.OfType<PetOption>().FirstOrDefault(option => option.Id == petId);
        if (pet is not null)
        {
            _petComboBox.SelectedItem = pet;
        }
    }

    private void LoadProductUsageRows(IReadOnlyList<ConsultationProductUsageItem> usages)
    {
        _productUsageRows.Clear();
        _productUsageRows.AddRange(usages.Select(usage => new ProductUsageRow(usage.ProductId, usage.ProductDescription, usage.Quantity, usage.ProductIsActive)));
        _productUsageBindingSource.ResetBindings(false);
    }

    private void AddProductUsage()
    {
        if (_productComboBox.SelectedItem is not ProductOption selected)
        {
            return;
        }

        var quantity = (int)_productQuantityNumericUpDown.Value;
        var existing = _productUsageRows.FirstOrDefault(row => row.ProductId == selected.Id);
        if (existing is null)
        {
            _productUsageRows.Add(new ProductUsageRow(selected.Id, selected.Description, quantity, true));
        }
        else
        {
            existing.Quantity += quantity;
        }

        _productUsageBindingSource.ResetBindings(false);
    }

    private void RemoveSelectedProductUsage()
    {
        if (_productUsageGrid.CurrentRow?.DataBoundItem is not ProductUsageRow selected)
        {
            return;
        }

        _productUsageRows.Remove(selected);
        _productUsageBindingSource.ResetBindings(false);
    }

    private IReadOnlyList<SaveConsultationProductUsage> BuildProductUsages()
    {
        _productUsageGrid.EndEdit();
        return _productUsageRows
            .Where(row => row.ProductId > 0)
            .Select(row => new SaveConsultationProductUsage(row.ProductId, row.Quantity))
            .ToList();
    }

    private void SelectVeterinarian(int veterinarianId)
    {
        var veterinarian = _veterinarianComboBox.Items.OfType<VeterinarianOption>().FirstOrDefault(option => option.Id == veterinarianId)
            ?? _veterinarianComboBox.Items.OfType<VeterinarianOption>().FirstOrDefault();
        if (veterinarian is not null)
        {
            _veterinarianComboBox.SelectedItem = veterinarian;
        }
    }

    private void EnsureVeterinarianOption(int veterinarianId, string veterinarianName)
    {
        if (_veterinarianComboBox.Items.OfType<VeterinarianOption>().Any(option => option.Id == veterinarianId))
        {
            return;
        }

        _veterinarianComboBox.Items.Add(new VeterinarianOption(veterinarianId, veterinarianName));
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

    private static string BuildAppointmentLabel(int appointmentId, DateTime? scheduledAt, string? motive)
    {
        var schedule = scheduledAt.HasValue ? scheduledAt.Value.ToString("g") : "sin fecha";
        return string.IsNullOrWhiteSpace(motive)
            ? $"#{appointmentId} - {schedule}"
            : $"#{appointmentId} - {schedule} - {motive}";
    }

    private static string BuildPetDisplayText(string petName, string clientName, string species, string? breed)
    {
        var classification = string.IsNullOrWhiteSpace(breed)
            ? species
            : $"{species} - {breed}";

        return string.IsNullOrWhiteSpace(classification)
            ? $"{petName} - {clientName}"
            : $"{petName} - {clientName} ({classification})";
    }

    private sealed record PetOption(int Id, string DisplayText);

    private sealed record VeterinarianOption(int Id, string DisplayText);

    private sealed record AppointmentOption(int? Id, string DisplayText)
    {
        public static AppointmentOption None() => new(null, "Sin turno vinculado");
    }

    private sealed record ProductOption(int Id, string Description, string DisplayText);

    private sealed class ProductUsageRow(int productId, string productDescription, int quantity, bool productIsActive)
    {
        public int ProductId { get; } = productId;
        public string ProductDescription { get; } = productDescription;
        public int Quantity { get; set; } = quantity;
        public bool ProductIsActive { get; } = productIsActive;
    }
}
