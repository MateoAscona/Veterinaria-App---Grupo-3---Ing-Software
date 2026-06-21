using VeterinaryApp.Application.Appointments;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Clients;
using VeterinaryApp.Application.Pets;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Appointments;

namespace VeterinaryApp.WinForms.Appointments;

public sealed class AppointmentListControl : UserControl
{
    private readonly AppointmentService _appointmentService;
    private readonly ClientService _clientService;
    private readonly PetService _petService;
    private readonly bool _canSave;
    private readonly TextBox _searchTextBox = new() { Width = 260 };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };

    public AppointmentListControl(AppointmentService appointmentService, ClientService clientService, PetService petService, ICurrentSession session, IPermissionService permissions)
    {
        _appointmentService = appointmentService;
        _clientService = clientService;
        _petService = petService;
        _canSave = session.User is not null && permissions.CanMutateAppointments(session.User.Role);
        Dock = DockStyle.Fill;

        ConfigureColumns();

        var searchButton = new Button { Text = "Buscar", Width = 90 };
        var newButton = new Button { Text = "Nuevo turno", Width = 110, Enabled = _canSave };
        var editButton = new Button { Text = _canSave ? "Editar" : "Ver", Width = 90 };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(0, 0, 0, 8) };
        top.Controls.AddRange([new Label { Text = "Cliente, motivo o profesional", AutoSize = true, Anchor = AnchorStyles.Left }, _searchTextBox, searchButton, newButton, editButton]);

        Controls.Add(_grid);
        Controls.Add(top);

        searchButton.Click += async (_, _) => await LoadAsync();
        newButton.Click += async (_, _) => await OpenDetailAsync(null);
        editButton.Click += async (_, _) => await OpenSelectedAsync();
        _grid.CellDoubleClick += async (_, _) => await OpenSelectedAsync();
        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var rows = (await _appointmentService.SearchAsync(_searchTextBox.Text))
            .Select(appointment => new AppointmentGridRow(
                appointment.Id,
                appointment.ScheduledAt,
                appointment.ClientName,
                appointment.Motive,
                appointment.AssignedDoctorName,
                appointment.AttendingPetCount,
                appointment.Status == AppointmentStatus.Scheduled,
                appointment.Status == AppointmentStatus.Completed,
                appointment.Status == AppointmentStatus.Canceled,
                appointment.Status == AppointmentStatus.NoShow))
            .ToList();

        _grid.DataSource = rows;
    }

    private async Task OpenSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not AppointmentGridRow selected)
        {
            return;
        }

        await OpenDetailAsync(selected.Id);
    }

    private async Task OpenDetailAsync(int? id)
    {
        using var form = new AppointmentDetailForm(_appointmentService, _clientService, _petService, id, _canSave);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadAsync();
        }
    }

    private void ConfigureColumns()
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(AppointmentGridRow.ScheduledAt),
            HeaderText = "Fecha y hora",
            Width = 135,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "g" }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(AppointmentGridRow.ClientName),
            HeaderText = "Cliente",
            Width = 180
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(AppointmentGridRow.Motive),
            HeaderText = "Motivo",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(AppointmentGridRow.AssignedDoctorName),
            HeaderText = "Veterinario",
            Width = 180
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(AppointmentGridRow.AttendingPetCount),
            HeaderText = "Mascotas",
            Width = 75
        });
        AddStatusColumn(nameof(AppointmentGridRow.IsScheduled), "Programado");
        AddStatusColumn(nameof(AppointmentGridRow.IsCompleted), "Completado");
        AddStatusColumn(nameof(AppointmentGridRow.IsCanceled), "Cancelado");
        AddStatusColumn(nameof(AppointmentGridRow.IsNoShow), "Ausente");
    }

    private void AddStatusColumn(string propertyName, string headerText) =>
        _grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            DataPropertyName = propertyName,
            HeaderText = headerText,
            Width = 85
        });

    private sealed record AppointmentGridRow(
        int Id,
        DateTime ScheduledAt,
        string ClientName,
        string Motive,
        string? AssignedDoctorName,
        int AttendingPetCount,
        bool IsScheduled,
        bool IsCompleted,
        bool IsCanceled,
        bool IsNoShow);
}
