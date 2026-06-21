namespace VeterinaryApp.Domain.Users;

public enum RoleName
{
    Admin = 1,
    Receptionist = 2,
    Veterinarian = 3,
    ReadOnly = 4
}

public sealed class Role
{
    public int Id { get; set; }
    public RoleName Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public ICollection<AppUser> Users { get; set; } = new List<AppUser>();
}
