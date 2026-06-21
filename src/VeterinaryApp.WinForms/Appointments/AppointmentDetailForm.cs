using VeterinaryApp.Application.Appointments;
using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Domain.Appointments;

namespace VeterinaryApp.WinForms.Appointments;

public sealed class AppointmentDetailForm : Form
{
    private readonly AppointmentService _appointmentService;
    private readonly ClientService _clientService;
    private readonly PetService _petService;
    private readonly int? _appointmentId;
    private readonly bool _canSave;
    private readonly TextBox _clientSearchTextBox = new() { Width = 210 };
    private readonly Button _clientSearchButton = new() { Text = "Buscar", Width = 90 };
    private readonly ComboBox _clientComboBox = new() { Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckedListBox _petsCheckedListBox = new() { Width = 320, Height = 100, CheckOnClick = true };
    private readonly ComboBox _doctorComboBox = new() { Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _scheduledDayPicker = new() { Width = 180, Format = DateTimePickerFormat.Short };
    private readonly ComboBox _slotComboBox = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _statusComboBox = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _motiveTextBox = new() { Width = 320, Multiline = true, Height = 70 };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Dictionary<int, List<PetOption>> _petOptionsByClient = [];

    public AppointmentDetailForm(AppointmentService appointmentService, ClientService clientService, PetService petService, int? appointmentId, bool canSave)
    {
        _appointmentService = appointmentService;
        _clientService = clientService;
        _petService = petService;
        _appointmentId = appointmentId;
        _canSave = canSave;
        Text = appointmentId.HasValue ? (_canSave ? "Detalle del turno" : "Ver turno") : "Nuevo turno";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(560, 560);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        _clientComboBox.DisplayMember = nameof(ClientOption.DisplayText);
        _petsCheckedListBox.DisplayMember = nameof(PetOption.DisplayText);
        _doctorComboBox.DisplayMember = nameof(DoctorOption.DisplayText);
        _statusComboBox.DisplayMember = nameof(StatusOption.DisplayText);
        _slotComboBox.DisplayMember = nameof(SlotOption.DisplayText);
        _clientSearchButton.Click += async (_, _) => await SearchClientsAsync();
        _clientSearchTextBox.KeyDown += async (_, eventArgs) =>
        {
            if (eventArgs.KeyCode == Keys.Enter)
            {
                eventArgs.SuppressKeyPress = true;
                await SearchClientsAsync();
            }
        };
        _clientComboBox.SelectedIndexChanged += async (_, _) => await RefreshPetChecklistAsync();
        _doctorComboBox.SelectedIndexChanged += async (_, _) => await RefreshAvailableSlotsAsync();
        _scheduledDayPicker.ValueChanged += async (_, _) => await RefreshAvailableSlotsAsync();

        Controls.Add(BuildLayout());
        Load += async (_, _) => await LoadAppointmentAsync();
    }

    private Control BuildLayout()
    {
        var saveButton = new Button { Text = "Guardar", Enabled = _canSave, Width = 90 };
        var cancelButton = new Button { Text = "Cerrar", Width = 90 };
        saveButton.Click += async (_, _) => await SaveAsync();
        cancelButton.Click += (_, _) => Close();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 9 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Cliente", BuildClientSelector());
        AddRow(layout, 1, "Mascotas asistentes", _petsCheckedListBox);
        AddRow(layout, 2, "Veterinario", _doctorComboBox);
        AddRow(layout, 3, "Día", _scheduledDayPicker);
        AddRow(layout, 4, "Horario", _slotComboBox);
        AddRow(layout, 5, "Estado", _statusComboBox);
        AddRow(layout, 6, "Motivo", _motiveTextBox);
        layout.Controls.Add(_messageLabel, 0, 7);
        layout.SetColumnSpan(_messageLabel, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.AddRange([cancelButton, saveButton]);
        layout.Controls.Add(actions, 1, 8);
        return layout;
    }

    private Control BuildClientSelector()
    {
        var searchPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Margin = Padding.Empty
        };
        searchPanel.Controls.AddRange([_clientSearchTextBox, _clientSearchButton]);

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
        selectorPanel.Controls.Add(_clientComboBox, 0, 1);
        return selectorPanel;
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private async Task LoadAppointmentAsync()
    {
        await LoadReferenceDataAsync();

        if (!_appointmentId.HasValue)
        {
            SelectStatus(AppointmentStatus.Scheduled);
            await RefreshAvailableSlotsAsync();
            ApplyReadOnlyState();
            return;
        }

        var appointment = await _appointmentService.GetAsync(_appointmentId.Value);
        if (appointment is null)
        {
            _messageLabel.Text = "No se encontró el turno.";
            ApplyReadOnlyState();
            return;
        }

        await LoadClientOptionsAsync(appointment.ClientName, appointment.ClientId);
        SelectClient(appointment.ClientId);
        await RefreshPetChecklistAsync(appointment.AttendingPets.Select(attendingPet => attendingPet.PetId));
        EnsureDoctorOption(appointment.AssignedDoctorUserId, appointment.AssignedDoctorName);
        SelectDoctor(appointment.AssignedDoctorUserId);
        SelectStatus(appointment.Status);
        _scheduledDayPicker.Value = appointment.ScheduledAt;
        await RefreshAvailableSlotsAsync(appointment.ScheduledAt);
        _motiveTextBox.Text = appointment.Motive;

        ApplyReadOnlyState();
    }

    private async Task LoadReferenceDataAsync()
    {
        _clientComboBox.Items.Clear();
        _petOptionsByClient.Clear();

        _doctorComboBox.Items.Clear();
        foreach (var doctor in await _appointmentService.GetAssignableDoctorsAsync())
        {
            _doctorComboBox.Items.Add(new DoctorOption(doctor.Id, doctor.DisplayName));
        }

        _statusComboBox.Items.Clear();
        foreach (var status in Enum.GetValues<AppointmentStatus>())
        {
            _statusComboBox.Items.Add(new StatusOption(status, TranslateStatus(status)));
        }

        if (_doctorComboBox.Items.Count > 0 && _doctorComboBox.SelectedIndex < 0)
        {
            _doctorComboBox.SelectedIndex = 0;
        }

        if (_statusComboBox.Items.Count > 0 && _statusComboBox.SelectedIndex < 0)
        {
            _statusComboBox.SelectedIndex = 0;
        }

        _petsCheckedListBox.Items.Clear();
        _slotComboBox.Items.Clear();
    }

    private async Task SearchClientsAsync(int? preferredClientId = null)
    {
        await LoadClientOptionsAsync(_clientSearchTextBox.Text, preferredClientId);
        await RefreshPetChecklistAsync();
    }

    private async Task LoadClientOptionsAsync(string? term, int? preferredClientId = null)
    {
        var clients = (await _clientService.SearchAsync(string.IsNullOrWhiteSpace(term) ? null : term.Trim()))
            .OrderBy(client => client.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(client => new ClientOption(client.Id, client.FullName))
            .ToList();

        if (preferredClientId.HasValue && clients.All(client => client.Id != preferredClientId.Value))
        {
            var preferredClient = await _clientService.GetAsync(preferredClientId.Value);
            if (preferredClient is not null)
            {
                clients.Add(new ClientOption(preferredClient.Id, preferredClient.FullName));
            }
        }

        _clientComboBox.Items.Clear();
        foreach (var client in clients.DistinctBy(client => client.Id))
        {
            _clientComboBox.Items.Add(client);
        }

        if (_clientComboBox.Items.Count == 0)
        {
            return;
        }

        if (preferredClientId.HasValue)
        {
            SelectClient(preferredClientId.Value);
            if (_clientComboBox.SelectedIndex >= 0)
            {
                return;
            }
        }

        _clientComboBox.SelectedIndex = 0;
    }

    private async Task RefreshPetChecklistAsync(IEnumerable<int>? selectedPetIds = null)
    {
        var desiredPetIds = selectedPetIds?.ToHashSet() ?? GetCheckedPetIds().ToHashSet();
        var clientId = (_clientComboBox.SelectedItem as ClientOption)?.Id;
        _petsCheckedListBox.Items.Clear();

        if (!clientId.HasValue)
        {
            return;
        }

        var pets = await GetPetsForClientAsync(clientId.Value);
        foreach (var pet in pets.OrderBy(pet => pet.DisplayText, StringComparer.OrdinalIgnoreCase))
        {
            _petsCheckedListBox.Items.Add(pet, desiredPetIds.Contains(pet.Id));
        }
    }

    private async Task<IReadOnlyList<PetOption>> GetPetsForClientAsync(int clientId)
    {
        if (_petOptionsByClient.TryGetValue(clientId, out var cachedPets))
        {
            return cachedPets;
        }

        var clientPets = new List<PetOption>();
        foreach (var petSummary in await _petService.SearchAsync(null))
        {
            var pet = await _petService.GetAsync(petSummary.Id);
            if (pet is not null && pet.ClientId == clientId)
            {
                clientPets.Add(new PetOption(petSummary.Id, pet.ClientId, BuildPetDisplayText(petSummary.Name, petSummary.Species, petSummary.Breed)));
            }
        }

        _petOptionsByClient[clientId] = clientPets;
        return clientPets;
    }

    private async Task RefreshAvailableSlotsAsync(DateTime? preferredSlot = null)
    {
        var selectedDoctorId = (_doctorComboBox.SelectedItem as DoctorOption)?.Id;
        var currentSlot = preferredSlot ?? (_slotComboBox.SelectedItem as SlotOption)?.Value;
        _slotComboBox.Items.Clear();

        if (!selectedDoctorId.HasValue)
        {
            return;
        }

        var day = DateOnly.FromDateTime(_scheduledDayPicker.Value);
        var slots = await _appointmentService.GetAvailableSlotsAsync(day, selectedDoctorId.Value, _appointmentId);
        foreach (var slot in slots)
        {
            _slotComboBox.Items.Add(new SlotOption(slot, slot.ToString("HH:mm")));
        }

        if (currentSlot.HasValue)
        {
            var matchingSlot = _slotComboBox.Items
                .OfType<SlotOption>()
                .FirstOrDefault(option => option.Value == currentSlot.Value);
            if (matchingSlot is not null)
            {
                _slotComboBox.SelectedItem = matchingSlot;
                return;
            }
        }

        if (_slotComboBox.Items.Count > 0)
        {
            _slotComboBox.SelectedIndex = 0;
        }
    }

    private void ApplyReadOnlyState()
    {
        _clientSearchTextBox.ReadOnly = !_canSave;
        _clientSearchButton.Enabled = _canSave;
        _clientComboBox.Enabled = _canSave;
        _petsCheckedListBox.Enabled = _canSave;
        _doctorComboBox.Enabled = _canSave;
        _scheduledDayPicker.Enabled = _canSave;
        _slotComboBox.Enabled = _canSave;
        _statusComboBox.Enabled = _canSave;
        _motiveTextBox.ReadOnly = !_canSave;
    }

    private async Task SaveAsync()
    {
        var clientId = (_clientComboBox.SelectedItem as ClientOption)?.Id ?? 0;
        var doctorId = (_doctorComboBox.SelectedItem as DoctorOption)?.Id;
        var status = (_statusComboBox.SelectedItem as StatusOption)?.Value ?? AppointmentStatus.Scheduled;

        if (_slotComboBox.SelectedItem is not SlotOption selectedSlot)
        {
            _messageLabel.Text = "Debe seleccionar un horario disponible para el turno.";
            return;
        }

        var scheduledAt = selectedSlot.Value;
        var offeredSlots = _slotComboBox.Items.OfType<SlotOption>().Select(option => option.Value).ToHashSet();
        if (!offeredSlots.Contains(scheduledAt))
        {
            _messageLabel.Text = "El horario seleccionado ya no está disponible. Elegí otro horario.";
            return;
        }

        var result = await _appointmentService.SaveAsync(new SaveAppointmentRequest(_appointmentId, clientId, scheduledAt, _motiveTextBox.Text, doctorId, status, GetCheckedPetIds().ToArray()));
        if (!result.Succeeded)
        {
            _messageLabel.Text = result.ErrorMessage;
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private IEnumerable<int> GetCheckedPetIds() =>
        _petsCheckedListBox.CheckedItems.OfType<PetOption>().Select(pet => pet.Id);

    private void SelectClient(int clientId)
    {
        var client = _clientComboBox.Items.OfType<ClientOption>().FirstOrDefault(option => option.Id == clientId);
        if (client is not null)
        {
            _clientComboBox.SelectedItem = client;
        }
    }

    private void SelectDoctor(int? doctorId)
    {
        var doctor = _doctorComboBox.Items.OfType<DoctorOption>().FirstOrDefault(option => option.Id == doctorId)
            ?? _doctorComboBox.Items.OfType<DoctorOption>().FirstOrDefault();
        if (doctor is not null)
        {
            _doctorComboBox.SelectedItem = doctor;
        }
    }

    private void EnsureDoctorOption(int? doctorId, string? doctorName)
    {
        if (!doctorId.HasValue || _doctorComboBox.Items.OfType<DoctorOption>().Any(option => option.Id == doctorId.Value))
        {
            return;
        }

        _doctorComboBox.Items.Add(new DoctorOption(doctorId, doctorName ?? $"Veterinario #{doctorId.Value}"));
    }

    private void SelectStatus(AppointmentStatus status)
    {
        var selected = _statusComboBox.Items.OfType<StatusOption>().FirstOrDefault(option => option.Value == status);
        if (selected is not null)
        {
            _statusComboBox.SelectedItem = selected;
        }
    }

    private static string TranslateStatus(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Scheduled => "Programado",
        AppointmentStatus.Completed => "Completado",
        AppointmentStatus.Canceled => "Cancelado",
        AppointmentStatus.NoShow => "Ausente",
        _ => status.ToString()
    };

    private static string BuildPetDisplayText(string petName, string species, string? breed)
    {
        var classification = string.IsNullOrWhiteSpace(breed)
            ? species
            : $"{species} - {breed}";

        return string.IsNullOrWhiteSpace(classification)
            ? petName
            : $"{petName} ({classification})";
    }

    private sealed record ClientOption(int Id, string DisplayText);
    private sealed record PetOption(int Id, int ClientId, string DisplayText);
    private sealed record DoctorOption(int? Id, string DisplayText);
    private sealed record SlotOption(DateTime Value, string DisplayText);
    private sealed record StatusOption(AppointmentStatus Value, string DisplayText);
}
