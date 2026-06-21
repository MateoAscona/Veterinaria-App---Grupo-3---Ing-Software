using VeterinaryApp.Application.Consultations;

namespace VeterinaryApp.WinForms.Consultations;

internal static class ConsultationGridSupport
{
    public static void ConfigureColumns(DataGridView grid)
    {
        grid.Columns.Clear();
        grid.AutoGenerateColumns = false;

        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ConsultationGridRow.PerformedAt),
            HeaderText = "Fecha",
            Width = 135,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "g" }
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ConsultationGridRow.PetName),
            HeaderText = "Mascota",
            Width = 150
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ConsultationGridRow.ClientName),
            HeaderText = "Cliente",
            Width = 180
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ConsultationGridRow.VeterinarianName),
            HeaderText = "Veterinario",
            Width = 180
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ConsultationGridRow.Fee),
            HeaderText = "Honorario",
            Width = 95,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ConsultationGridRow.AppointmentReference),
            HeaderText = "Origen",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });
    }

    public static List<ConsultationGridRow> CreateRows(IEnumerable<ConsultationSummary> consultations) =>
        consultations
            .Select(consultation => new ConsultationGridRow(
                consultation.Id,
                consultation.PerformedAt,
                consultation.PetName,
                consultation.ClientName,
                consultation.VeterinarianName,
                consultation.Fee,
                consultation.AppointmentId.HasValue ? $"Turno #{consultation.AppointmentId.Value}" : "Sin turno"))
            .ToList();
}

internal sealed record ConsultationGridRow(
    int Id,
    DateTime PerformedAt,
    string PetName,
    string ClientName,
    string VeterinarianName,
    decimal Fee,
    string AppointmentReference);
